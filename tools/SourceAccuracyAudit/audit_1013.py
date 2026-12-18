"""Accuracy audit for 1.0.13 (read-only): every paragraph of 40 sampled documents per source and language
against the text Poppler pdftotext extracts from the document's own PDF.

The database is opened read-only and immutable (no -wal/-shm is touched). Output goes to OUT.

  python -I -X utf8 tools\\SourceAccuracyAudit\\audit_1013.py [group ...]

Per paragraph, the first test that passes gives its class:
  identical      the paragraph occurs in the PDF text, ignoring only line breaks and repeated spaces
  typography     identical once curly quotes, dashes, ellipsis, ligatures, nbsp are written plainly
  line_end       identical once a dash / hyphen at the end of a PDF line is joined to the next line
  page_break     identical once page furniture (page numbers, running heads) is taken out of the PDF
  spacing        same characters, only spaces differ (glued or split words)
  words          different words (example taken from a word alignment with the whole PDF)
Structure (word alignment of the whole document with the PDF, PDF paragraphs cut on printed numbers or,
for unnumbered publications, on blank lines): merged, split, missing (PDF text absent from the
database), extra (database text absent from the PDF), wrong numbering.
"""
import collections, difflib, json, os, random, re, sqlite3, subprocess, sys, uuid

DB = os.environ.get('MF_DB', r"E:\My Projects\MessageFlow\database\messageflow.db")
OUT = os.environ.get('MF_AUDIT_OUT', r"E:\Cache\mf\audit-1.0.13")
TMP = os.path.join(OUT, 'tmp')
SEED = 1013
SAMPLE = 40

GROUPS = {
    'branham-en': ("Brother Branham, English", "s.SourceFilePath like '%Br William Marrion Branham%'", 'branham'),
    'branham-fr': ("Brother Branham, French", "s.SourceFilePath like '%Brother_Branham_French_Sermons%'", 'branham'),
    'branham-sw': ("Brother Branham, Kiswahili", "s.SourceFilePath like '%Brother_Branham_kiswahili_sermon%'", 'branham'),
    'frank-en-lit': ("Brother Frank, English publications", "s.AuthorId=3 and s.Language='en' and "
                     "(s.SourceFilePath like '%Litreture (Bro Frank)%' or s.SourceFilePath like '%custom-library%')", 'plain'),
    'frank-en-retr': ("Brother Frank, English broadcasts", "s.SourceFilePath like '%Retransmissions\\EN\\%'", 'retr'),
    'frank-fr-retr': ("Brother Frank, French broadcasts and meetings", "s.SourceFilePath like '%Retransmissions\\FR\\%'", 'retr'),
}

TYPO = {'\u2019': "'", '\u2018': "'", '\u201a': "'", '\u201b': "'", '\u201c': '"', '\u201d': '"', '\u201e': '"',
        '\u201f': '"', '\u2014': '-', '\u2013': '-', '\u2010': '-', '\u2011': '-', '\u2012': '-', '\u2212': '-',
        '\u00a0': ' ', '\u202f': ' ', '\u2009': ' ', '\u00ad': '', '\u2026': '...', '\ufeff': '', '\u2032': "'",
        '\u02bc': "'", '\ufb00': 'ff', '\ufb01': 'fi', '\ufb02': 'fl', '\ufb03': 'ffi', '\ufb04': 'ffl',
        '\u00ab': '"', '\u00bb': '"', '\u2039': "'", '\u203a': "'"}
TYPO_T = str.maketrans(TYPO)
TOKEN = re.compile(r'[-"\'.,;:!?()\[\]]|[^\s\-"\'.,;:!?()\[\]]+')
PRIVATE = re.compile('[\ue000-\uf8ff]')
TRAILER = re.compile(r'ALL RIGHTS RESERVED|Copyright Notice|Copyright notice|TOUS DROITS|HAKI ZOTE|Avis de droits|'
                     r'VOICE OF GOD RECORDINGS|Ujumbe huu (?:wa|uliohubiriwa na) Ndugu William Marrion Branham|'
                     r'Jumbe hiz[ao] za Ndugu William|Ce Message de Frère William Marrion Branham|'
                     r'Ces Messages de Frère William Marrion Branham')


def ws(s):
    return re.sub(r'\s+', ' ', s).strip()


def tr(s):
    return s.translate(TYPO_T)


CAPS_FURNITURE = True  # False for the broadcast PDFs: printed without running heads, their capital lines are text


def is_furniture(line):
    t = PRIVATE.sub('', line).strip()
    if not t:
        return True
    if re.fullmatch(r'\d{1,4}', t):
        return True
    letters = re.sub(r'[^A-Za-z\u00C0-\u024F]', '', t)
    return CAPS_FURNITURE and len(letters) >= 4 and letters.upper() == letters and len(t) < 160


def align(a, b):
    """difflib-style opcodes for token lists a, b (git diff --minimal, Myers in C)."""
    key = uuid.uuid4().hex
    fa, fb = os.path.join(TMP, key + '.a'), os.path.join(TMP, key + '.b')
    for f, toks in ((fa, a), (fb, b)):
        with open(f, 'w', encoding='utf-8', newline='\n') as h:
            h.write('\n'.join(toks) + '\n')
    # run outside any repository: a repository's attributes (Git LFS on *.a) would rewrite the files
    r = subprocess.run(['git', 'diff', '--no-index', '--no-color', '-U0', '--minimal', fa, fb],
                       capture_output=True, cwd=TMP)
    os.remove(fa); os.remove(fb)
    hunks = []
    for line in r.stdout.decode('utf-8', 'replace').split('\n'):
        m = re.match(r'^@@ -(\d+)(?:,(\d+))? \+(\d+)(?:,(\d+))? @@', line)
        if m:
            a0 = int(m.group(1)); al = 1 if m.group(2) is None else int(m.group(2))
            b0 = int(m.group(3)); bl = 1 if m.group(4) is None else int(m.group(4))
            i1 = a0 - 1 if al > 0 else a0
            j1 = b0 - 1 if bl > 0 else b0
            hunks.append((i1, i1 + al, j1, j1 + bl))
    ops, pi, pj = [], 0, 0
    for i1, i2, j1, j2 in hunks:
        if i1 > pi or j1 > pj:
            ops.append(('equal', pi, i1, pj, j1))
        ops.append(('replace' if (i2 > i1 and j2 > j1) else ('delete' if i2 > i1 else 'insert'), i1, i2, j1, j2))
        pi, pj = i2, j2
    if pi < len(a) or pj < len(b):
        ops.append(('equal', pi, len(a), pj, len(b)))
    return ops


def pdf_text(path):
    r = subprocess.run(['pdftotext', '-enc', 'UTF-8', path, '-'], capture_output=True)
    return r.stdout.decode('utf-8', 'replace').replace('\r', '').replace('\f', '\n')


def cut_trailer(lines):
    for k in range(len(lines)):
        if TRAILER.search(lines[k]) and k > len(lines) * 0.5:
            lines, rest = lines[:k], lines[k:]
            # the VGR books close the sermon with a drop-cap mark followed by its code, title and place
            for q in range(len(lines) - 1, int(len(lines) * 0.8), -1):
                if PRIVATE.search(lines[q]):
                    m = PRIVATE.search(lines[q])
                    return lines[:q] + [lines[q][:m.start()]], lines[q:] + rest
            return lines, rest
    return lines, []


def pdf_paragraphs(lines, kind):
    """[(printed number or None, [(line, furniture?)])]; paragraph 0 is the front matter."""
    paras = [[None, []]]
    if kind == 'plain':
        cur = paras[0]
        started = False
        for l in lines:
            if not l.strip():
                if started:
                    cur = [None, []]; paras.append(cur); started = False
                continue
            cur[1].append((l, is_furniture(l)))
            started = True
        return [p for p in paras if p[1]]
    # Printed numbers are read in sequence: at the start of a line (the expected number or up to two
    # more), or inside a line right after the end of a sentence (only the expected number).
    expected = 1
    for l in lines:
        if is_furniture(l):
            paras[-1][1].append((l, True))
            continue
        if kind == 'branham' and len(paras) == 1 and expected == 1 and PRIVATE.search(l):
            # the drop-cap mark of the VGR books opens paragraph 1, which has no printed number
            paras.append([1, []]); expected = 2
        cuts = []
        for m in re.finditer(r'(?:^\s*|(?<=[.!?"”’)\]…:;] ))(\d{1,4})\s+(?=\S)', l):
            n = int(m.group(1))
            at_start = not l[:m.start(1)].strip()
            if not at_start and l[m.end():m.end() + 1].isdigit():
                continue
            if (at_start and expected <= n <= expected + 2) or n == expected:
                cuts.append((m.start(1), n)); expected = n + 1
        pos = 0
        for c, n in cuts:
            if l[pos:c].strip():
                paras[-1][1].append((l[pos:c], False))
            paras.append([n, []]); pos = c
        if l[pos:].strip():
            paras[-1][1].append((l[pos:], False))
    return paras


def nohy(s):
    # pdftotext drops the hyphen of a word cut at the end of a line ("Jésus-|Christ" -> "JésusChrist")
    return re.sub(r'(?<=\w)-(?=\w)', '', s)


def diff_example(t, P, skip_spaces=False):
    """First character-level difference between paragraph t and the matching place of P: (db, pdf) snippets."""
    start = -1
    for k in range(0, max(1, len(t) - 30), 30):
        q = P.find(t[k:k + 30])
        if q >= 0:
            start = max(0, q - k); break
    if start < 0:
        return None
    win = P[start:start + len(t) + 200]
    sm = difflib.SequenceMatcher(None, t, win, autojunk=False)
    for op, i1, i2, j1, j2 in sm.get_opcodes():
        if op != 'equal':
            if op == 'insert' and i1 >= len(t):
                break
            if skip_spaces and re.sub(r'\s', '', t[i1:i2]) == re.sub(r'\s', '', win[j1:j2]):
                continue
            return (t[max(0, i1 - 30):i2 + 30], win[max(0, j1 - 30):j2 + 30])
    return None


def tight(s):
    """Spaces around punctuation taken out, so a 'words' example shows the real word difference."""
    return re.sub(r'\s*([-.,;:!?"\'()\[\]])\s*', r'\1', s)


def letters(s):
    return re.sub(r'[^\w]', '', tr(s)).lower()


def title_core(t):
    t = re.sub(r'\s*\((\d{4}-\d{2}-\d{2}|\d{4})[^()]*\)\s*$', '', t)  # "(1990-07-14, Annaberg)" added by the import
    return t


def find_date(date, blob):
    if not date:
        return None
    y, m, d = date[:10].split('-')
    pats = [f'{y}-{m}-{d}', f'{y}.{m}.{d}', f'{d}.{m}.{y}', f'{int(d)}. {int(m)}. {y}', f'{d}. {m}. {y}',
            f'{y[2:]}-{m}{d}', f'{y}{m}{d}', f'{y}-{m}', f'{y}{m}', f'{y}.{m}']
    return any(p in blob for p in pats)


def audit_doc(con, sid, kind):
    global CAPS_FURNITURE
    CAPS_FURNITURE = kind != 'retr'
    s = con.execute("select Id,Title,SermonCode,Date,Year,SourceFilePath,Language from Sermons where Id=?", (sid,)).fetchone()
    _, title, code, date, year, src, lang = s
    path = re.sub(r'^[Dd]:', 'E:', src)
    paras = con.execute("select ParagraphNumber,Text from SermonParagraphs where SermonId=? order by ParagraphNumber,Id",
                        (sid,)).fetchall()
    doc = {'id': sid, 'title': title, 'code': code, 'date': date, 'file': path, 'paragraphs': len(paras)}
    if not os.path.exists(path):
        doc['error'] = 'PDF not found'
        return doc
    raw = pdf_text(path)
    lines, trailer = cut_trailer(raw.split('\n'))
    # --- per-paragraph text classes (independent of segmentation)
    P1 = ws(raw)
    P2 = ws(tr(raw))
    P3 = re.sub(r'(?<=\w)- (?=\w)', '-', P2)
    P3b = re.sub(r'(?<=\w)- (?=\w)', '', P2)
    body = '\n'.join(l for l in lines if not is_furniture(l))
    P4 = re.sub(r'(?<=\w)- (?=\w)', '-', ws(tr(PRIVATE.sub('', body))))
    P4b = re.sub(r'(?<=\w)- (?=\w)', '', ws(tr(PRIVATE.sub('', body))))
    P3n = nohy(P3)
    P5 = re.sub(r'\s+', '', P4)
    P5n = nohy(re.sub(r'\s+', '', P4b))
    cls = []
    for n, t in paras:
        t1 = ws(t)
        if not t1:
            cls.append('empty')
        elif t1 in P1:
            cls.append('identical')
        else:
            t2 = ws(tr(t))
            if t2 in P2:
                cls.append('typography')
            elif t2 in P3 or t2 in P3b or nohy(t2) in P3n:
                cls.append('line_end')
            elif t2 in P4 or t2 in P4b:
                cls.append('page_break')
            elif re.sub(r'\s+', '', t2) in P5 or nohy(re.sub(r'\s+', '', t2)) in P5n:
                cls.append('spacing')
            else:
                cls.append('words')
    # --- structure: whole-document word alignment
    pp = pdf_paragraphs(lines, kind)
    b, bpar, bfurn = [], [], []
    for j, (num, plines) in enumerate(pp):
        for l, furn in plines:
            for m in TOKEN.finditer(tr(PRIVATE.sub('', l))):
                b.append(m.group(0)); bpar.append(j); bfurn.append(furn)
    a, apar = [], []
    for i, (n, t) in enumerate(paras):
        for m in TOKEN.finditer(tr(t)):
            a.append(m.group(0)); apar.append(i)
    ops = align(a, b)
    a2b = {}
    for op, i1, i2, j1, j2 in ops:
        if op == 'equal':
            for k in range(i2 - i1):
                a2b[i1 + k] = j1 + k
    dbmap = [collections.Counter() for _ in paras]
    pdfmap = [collections.Counter() for _ in pp]
    for i, j in a2b.items():
        dbmap[apar[i]][bpar[j]] += 1
        pdfmap[bpar[j]][apar[i]] += 1
    dbsize = collections.Counter(apar)
    pdfsize = collections.Counter(j for j, f in zip(bpar, bfurn) if not f)
    pdfcov = collections.Counter(bpar[j] for j in a2b.values() if not bfurn[j])
    numbered = kind in ('branham', 'retr')
    issues = collections.defaultdict(list)
    for i, (n, t) in enumerate(paras):
        tot = dbsize[i]
        if not tot:
            continue
        got = sum(dbmap[i].values())
        if got < 0.5 * tot:
            issues['extra'].append({'db': n, 'text': ws(t)[:110]})
            continue
        big = [j for j, c in dbmap[i].items() if j > 0 and c >= max(3, 0.15 * pdfsize[j])]
        if numbered and len(big) >= 2:
            issues['merged'].append({'db': n, 'pdf': [pp[j][0] for j in sorted(big)], 'text': ws(t)[:110]})
        main = dbmap[i].most_common(1)[0][0]
        printed = pp[main][0]
        if kind == 'branham' and main > 0 and printed is not None and printed != n and len(big) < 2:
            issues['numbering'].append({'db': n, 'pdf': printed, 'text': ws(t)[:80]})
        if kind == 'retr' and main > 0 and printed is not None:
            m = re.match(r'^\s*(\d{1,4})\s', t)
            if m and int(m.group(1)) != printed:
                issues['numbering'].append({'db': n, 'in_text': int(m.group(1)), 'pdf': printed, 'text': ws(t)[:80]})
    for j, (num, plines) in enumerate(pp):
        if j == 0 or pdfsize[j] < 3:
            continue
        parts = [i for i, c in pdfmap[j].items() if c >= max(3, 0.2 * pdfsize[j])]
        if numbered and len(parts) >= 2:
            issues['split'].append({'pdf': num, 'db': [paras[i][0] for i in sorted(parts)],
                                    'text': ws(' '.join(l for l, f in plines))[:110]})
        if pdfcov[j] < 0.5 * pdfsize[j]:
            issues['missing'].append({'pdf': num, 'text': ws(' '.join(l for l, f in plines if not f))[:110]})
    # word examples for 'words' paragraphs: first difference inside the paragraph
    examples = []
    for op, i1, i2, j1, j2 in ops:
        if op == 'equal' or i1 >= len(a) or i2 == i1:
            continue
        i = apar[i1]
        if cls[i] != 'words':
            continue
        if j2 > j1 and all(bfurn[j] for j in range(j1, j2)) and op == 'insert':
            continue
        examples.append({'db': paras[i][0], 'db_text': ' '.join(a[max(0, i1 - 3):i2 + 3]),
                         'pdf_text': ' '.join(b[max(0, j1 - 3):j2 + 3])})
    seen, ex = set(), []
    for e in examples:
        if e['db'] not in seen:
            seen.add(e['db']); ex.append(e)
    detail = {}
    percls = collections.Counter()
    for i, (n, t) in enumerate(paras):
        c = cls[i]
        if c in ('identical', 'empty') or (c != 'words' and percls[c] >= 8):
            continue
        percls[c] += 1
        if c == 'typography':
            e = diff_example(ws(t), P1)
        elif c in ('line_end', 'page_break'):
            e = diff_example(ws(tr(t)), P2)
        else:
            e = diff_example(ws(tr(t)), P4, skip_spaces=(c == 'words'))
            if e is None and c == 'words':
                e = diff_example(tight(ws(tr(t))), tight(P4), skip_spaces=True) or \
                    diff_example(tight(nohy(ws(tr(t)))), tight(nohy(P4)), skip_spaces=True)
        detail[str(n)] = {'class': c, 'db': e[0], 'pdf': e[1]} if e else {'class': c, 'db': ws(t)[:100], 'pdf': None}
    doc['examples'] = detail
    doc['classes'] = dict(collections.Counter(cls))
    doc['class_by_para'] = {str(paras[i][0]): c for i, c in enumerate(cls) if c not in ('identical',)}
    doc['word_examples'] = ex[:20]
    doc['pdf_paragraphs'] = len(pp) - 1
    doc['issues'] = {k: v for k, v in issues.items()}
    # --- metadata
    head = raw[:4000]
    fname = os.path.basename(path)
    meta = {}
    tc = letters(title_core(title))
    meta['title_in_pdf'] = bool(tc) and (tc in letters(head) or tc in letters(fname))
    if kind == 'branham':
        fc = re.search(r'(\d\d-\d{4}[A-Z]?)', fname)
        meta['code_matches_file'] = bool(fc) and code.endswith(fc.group(1))
        meta['code_in_pdf'] = bool(fc) and fc.group(1) in raw
        meta['date_matches_code'] = bool(fc) and date is not None and date[2:4] + '-' + date[5:7] + date[8:10] == fc.group(1)[:7]
    else:
        meta['date_in_pdf_or_file'] = find_date(date, head + ' ' + fname) if date else None
    doc['meta'] = meta
    return doc


def main():
    os.makedirs(TMP, exist_ok=True)
    con = sqlite3.connect(f'file:{DB}?mode=ro&immutable=1', uri=True)
    groups = sys.argv[1:] or list(GROUPS)
    for g in groups:
        label, where, kind = GROUPS[g]
        ids = [r[0] for r in con.execute(f"select s.Id from Sermons s where {where} order by s.Id")]
        sample = sorted(random.Random(SEED).sample(ids, min(SAMPLE, len(ids))))
        outp = os.path.join(OUT, f'{g}.jsonl')
        done = set()
        if os.path.exists(outp):
            done = {json.loads(l)['id'] for l in open(outp, encoding='utf-8')}
        with open(outp, 'a', encoding='utf-8') as f:
            for k, sid in enumerate(sample):
                if sid in done:
                    continue
                try:
                    d = audit_doc(con, sid, kind)
                except Exception as e:  # report, never stop the run
                    d = {'id': sid, 'error': repr(e)}
                d['group'] = g; d['population'] = len(ids)
                f.write(json.dumps(d, ensure_ascii=False) + '\n'); f.flush()
                print(f'{g} {k + 1}/{len(sample)} {sid} {d.get("classes")}', flush=True)


if __name__ == '__main__':
    main()
