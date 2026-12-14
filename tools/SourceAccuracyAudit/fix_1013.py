"""Phase 1b (1.0.13): corrections derived only from the source PDFs, written as "sermon" operations for
tools/ApplySourceCorrections (which checks the stored paragraph ids and recomputes the search columns).

Every character of the new text comes either from the PDF (Poppler pdftotext) or, where the PDF reader
cannot be trusted, from the text already stored. Words are never invented: a PDF word that the database
lacks is never added, except a number followed by a full stop ("Job 14.", question "75.") and a dash, the
two kinds of loss found by the audit. Each document is checked word by word against the stored text and
left unchanged if anything else differs.

  python -I -X utf8 fix_1013.py vocab                 word list per language (from the database)
  python -I -X utf8 fix_1013.py run [sermonId ...]    write OUT/corrections.jsonl and OUT/log.jsonl
"""
import collections, difflib, json, os, pickle, re, sqlite3, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import audit_1013 as A

DB = os.environ.get('MF_DB', r"E:\Cache\mf\fix-1.0.13\messageflow.db")
OUT = os.environ.get('MF_FIX_OUT', r"E:\Cache\mf\fix-1.0.13")
A.TMP = os.path.join(OUT, 'tmp')
NEEDS_REVIEW = {'CL-2009-04'}  # unreadable font: not corrected, hidden for review

LIG = str.maketrans({'\ufb00': 'ff', '\ufb01': 'fi', '\ufb02': 'fl', '\ufb03': 'ffi', '\ufb04': 'ffl', '\u00ad': '',
                     '\ufeff': '', '\u200b': '', '\u200c': '', '\u200d': ''})
PCH = '\\-\u2013\u2014\u2010\u2011\u2012\u2212"\u201c\u201d\u201e\u201f\u00ab\u00bb\'\u2018\u2019\u201a\u201b.,;:!?()\\[\\]\u2026'
TOKRAW = re.compile(f'[{PCH}]|[^\\s{PCH}]+')
DASHES = set('-\u2013\u2014\u2010\u2011\u2012\u2212')
WORDCH = re.compile(r'\w')


class Tok:
    __slots__ = ('text', 'ws', 'lb', 'para', 'flag')

    def __init__(self, text, ws, lb, para, flag=None):
        self.text, self.ws, self.lb, self.para, self.flag = text, ws, lb, para, flag


CONTROL = re.compile('[\x00-\x08\x0b\x0e-\x1f]')


def clean_raw(s):
    return CONTROL.sub('', A.PRIVATE.sub('', s.translate(LIG)))


# Phase 1c: PDF-only runs that a person checked as real text missing from the database
# (MF_RESTORE = JSON {code: [{"run": text as logged, "keep": prefix to keep or null}]}).
RESTORE = json.load(open(os.environ['MF_RESTORE'], encoding='utf-8')) if os.environ.get('MF_RESTORE') else {}


def tokenize(s, para, first_ws, out):
    pos = 0
    for m in TOKRAW.finditer(s):
        ws = s[pos:m.start()] if pos else first_ws + s[:m.start()]
        out.append(Tok(m.group(0), ws, '\n' in ws, para))
        pos = m.end()
    return out


def units(toks):
    """Alignment units: one per key character group; '…' becomes three '.' units of one token."""
    u = []
    for i, t in enumerate(toks):
        k = A.tr(t.text)
        if len(k) > 1 and not WORDCH.search(k):
            for p, ch in enumerate(k):
                u.append((ch, i, p))
        else:
            u.append((k, i, 0))
    return u


def norm_ws(w):
    if not w:
        return ''
    if '\u202f' in w:
        return '\u202f'
    if '\u00a0' in w:
        return '\u00a0'
    return ' '


def choose_ws(prev, cur, dbw, pdfw, lang, nxt='', prev2=''):
    d, p = norm_ws(dbw), norm_ws(pdfw)
    if bool(d) == bool(p):
        return p
    if prev == ',' and prev2[-1:].isdigit() and re.fullmatch(r'\d{3}', cur):
        return p                                   # "11,000" or the list "1, 200": as printed
    if prev[-1:] in DASHES or cur[:1] in DASHES:
        return d                                   # a dash at a PDF line end is joined as printed
    if p in ('\u202f', '\u00a0'):
        return p                                   # a typographic space printed in the PDF
    if cur in ("'", '\u2019') and prev[-1:].isalpha() and re.fullmatch(r'(?i)s|t|ll|re|ve|d|m', nxt or ''):
        return d                                   # "leaf ’s": a gap the reader saw after an italic letter
    if cur[:1] in '?!;:\u00bb' or prev[-1:] == '\u00ab':
        return p if lang == 'fr' else d            # French spacing; elsewhere a reader artefact
    if '\n' in pdfw and not d:
        return d                                   # a PDF line break the text never had
    if d and not p and not ((prev[-1:] == ':' and cur[:1].isdigit()) or cur[:1] in ',.;:!?)]\u201d\u2019\u00bb"\''
                            or prev[-1:] in '([\u201c\u2018\u00ab'):
        return d                                   # text set apart in the PDF layout: the space stays
    return p


def plines_index(lines, line, done):
    """Index of `line` in the PDF lines, searching forward from the last token's line."""
    start = done[-1] if done else 0
    for k in range(start, len(lines)):
        if line.strip() and line.strip() in lines[k]:
            return k
    return -1


def caps(s):
    return re.sub(r'[^A-ZÀ-ÖØ-Þ]', '', A.tr(s).upper())


def letters_of(s):
    return re.sub(r'[\W_]', '', A.tr(s).lower())


VOCAB = None


def known(word, lang, minimum=3):
    global VOCAB
    if VOCAB is None:
        VOCAB = pickle.load(open(os.path.join(OUT, 'vocab.pkl'), 'rb'))
    return VOCAB.get(lang, {}).get(A.tr(word).lower(), 0) >= minimum


def build_vocab():
    con = sqlite3.connect(f'file:{DB}?mode=ro&immutable=1', uri=True)
    vocab = collections.defaultdict(collections.Counter)
    for lang, t in con.execute('select s.Language, p.Text from SermonParagraphs p join Sermons s on s.Id=p.SermonId'):
        for m in TOKRAW.finditer(t):
            w = m.group(0)
            if WORDCH.search(w):
                vocab[lang][A.tr(w).lower()] += 1
    pickle.dump(dict(vocab), open(os.path.join(OUT, 'vocab.pkl'), 'wb'))
    print({k: len(v) for k, v in vocab.items()})


def kind_of(path, author):
    if 'Retransmissions' in path:
        return None                                # imported from the source text itself: exact already
    return 'branham' if author == 1 else 'plain'


def fix_doc(con, sid, allow_recut=True):
    s = con.execute("select Id,AuthorId,Language,SermonCode,SourceFilePath,Title from Sermons where Id=?", (sid,)).fetchone()
    _, author, lang, code, src, title = s
    kind = kind_of(src, author)
    log = {'id': sid, 'code': code, 'lang': lang, 'kind': kind, 'changes': collections.Counter()}
    if kind is None or code in NEEDS_REVIEW:
        log['skip'] = 'retransmission' if kind is None else 'needs review'
        return None, log
    path = re.sub(r'^[Dd]:', 'E:', src)
    if not os.path.exists(path):
        log['skip'] = 'PDF not found'
        return None, log
    rows = con.execute("select Id,ParagraphNumber,Text,PageNumber from SermonParagraphs where SermonId=? "
                       "order by ParagraphNumber,Id", (sid,)).fetchall()
    A.CAPS_FURNITURE = True
    raw = A.pdf_text(path)
    lines, _ = A.cut_trailer(raw.split('\n'))
    furn_caps = collections.Counter()
    page_numbers = set()
    for l in lines:
        t = A.PRIVATE.sub('', l).strip()
        if re.fullmatch(r'\d{1,4}', t):
            page_numbers.add(t)
        elif t and A.is_furniture(l):
            c = caps(t)
            if len(c) >= 4:
                furn_caps[c] += 1
    # ---------- PDF tokens
    pp = A.pdf_paragraphs(lines, 'branham' if kind == 'branham' else 'plain')
    if kind == 'branham' and len(pp) > 1 and pp[1][0] == 2:
        # paragraph 1 carries no printed number (drop cap): the text before number 2 is paragraph 1
        pp = [[None, [x for x in pp[0][1] if x[1]]], [1, [x for x in pp[0][1] if not x[1]]]] + pp[1:]
    ptoks = []
    ptok_line = []    # index in `lines` of each PDF token (for the report of words never added)
    for j, (num, plines) in enumerate(pp):
        first = True
        for l, furn in plines:
            if furn:
                continue
            orig = l
            if first and j > 0 and num is not None:
                # the printed paragraph number is structure, not text
                l = re.sub(r'^\s*%d(?=\s)' % num, '', l, count=1)
            before = len(ptoks)
            tokenize(clean_raw(l), j, '\n' if ptoks else '', ptoks)
            ptok_line.extend([plines_index(lines, orig, ptok_line)] * (len(ptoks) - before))
            first = False
    pnums = [num for num, _ in pp[1:]]
    # ---------- DB tokens (a page number glued at the end of a paragraph is split off)
    dtoks = []
    for i, (pid, n, text, page) in enumerate(rows):
        start = len(dtoks)
        tokenize(text, i, '\n' if i else '', dtoks)
        if kind == 'plain' and i + 1 < len(rows) and len(dtoks) > start:
            last = dtoks[-1]
            m = re.fullmatch(r'(.*?\D)?(\d{1,3})', last.text)
            nxt = rows[i + 1][2].lstrip()
            if m and m.group(2) in page_numbers and nxt[:1].islower():
                if m.group(1):
                    last.text = m.group(1)
                    dtoks.append(Tok(m.group(2), '', False, i, 'pagenum'))
                else:
                    last.flag = 'pagenum'
    ua, ub = units(dtoks), units(ptoks)
    ops = A.align([k for k, _, _ in ua], [k for k, _, _ in ub])
    # ---------- walk
    out = []          # [text, ws, para_db, para_pdf]
    merge = {}        # DB paragraph -> previous DB paragraph (page-number cut)
    emitted_pdf = set()
    emitted_db = set()
    dropped_words = []
    dropped_idx = set()
    inserted_words = []
    ch = log['changes']
    pending_join = [False]
    last_pdf_para = [None]

    def emit(text, ws, pdb, ppdf):
        if pending_join[0] and out:
            ws = ''
            pending_join[0] = False
        out.append([text, ws, pdb, ppdf])

    def keep_db(i):
        t = dtoks[i]
        if i in emitted_db:
            return
        emitted_db.add(i)
        emit(t.text, norm_ws(t.ws) if not t.lb else ' ', t.para, last_pdf_para[0])

    def drop_run(idxs):
        """Running heads, titles, printer marks and page numbers that are not paragraph text."""
        texts = [dtoks[i].text for i in idxs]
        joined = ' '.join(texts)
        if any(dtoks[i].flag == 'pagenum' for i in idxs) and all(dtoks[i].flag == 'pagenum' or not WORDCH.search(dtoks[i].text) for i in idxs):
            p = dtoks[idxs[-1]].para
            if p + 1 < len(rows):
                merge[p + 1] = p
            ch['page_number_cut'] += 1
            return True
        if 'indd' in joined and 'Druckbogen' in joined:
            ch['printer_mark'] += 1
            return True
        c = caps(joined)
        letters = re.sub(r'[^A-Za-zÀ-ÿ]', '', A.tr(joined))
        if len(c) >= 6 and letters and sum(1 for x in letters if x.isupper()) >= 0.85 * len(letters):
            for f, count in furn_caps.items():
                if count >= 2 and (c == f or (len(c) >= 10 and c in f)):
                    ch['running_head_or_title'] += 1
                    return True
        return False

    def delete_ops(i1, i2):
        idx = sorted({ua[k][1] for k in range(i1, i2)} - emitted_db)
        # runs split at DB paragraph boundaries
        runs, cur = [], []
        for i in idx:
            if cur and (dtoks[i].para != dtoks[cur[-1]].para or i != cur[-1] + 1):
                runs.append(cur); cur = []
            cur.append(i)
        if cur:
            runs.append(cur)
        for r in runs:
            if drop_run(r):
                emitted_db.update(r)
                dropped_idx.update(r)
                dropped_words.extend(dtoks[i].text for i in r)
            else:
                for i in r:
                    keep_db(i)

    def insert_ops(j1, j2):
        idx = sorted({ub[k][1] for k in range(j1, j2)} - emitted_pdf)
        texts = [ptoks[j].text for j in idx]
        if not idx:
            return
        nxt = ptoks[idx[-1] + 1] if idx[-1] + 1 < len(ptoks) else None
        prev = out[-1][0] if out else ''
        run = CONTROL.sub('', ' '.join(texts)).strip()
        for entry in RESTORE.get(code, []):
            if CONTROL.sub('', entry['run']).strip() != run or entry.get('used'):
                continue
            entry['used'] = True
            keep = idx
            if entry.get('keep'):
                n_keep = len(entry['keep'].split())
                keep = idx[:n_keep]
            # a list number ("1.", "5)") between two database paragraphs starts the next paragraph
            last = max(emitted_db) if emitted_db else -1
            boundary = 0 <= last < len(dtoks) - 1 and dtoks[last + 1].para != dtoks[last].para
            to_next = boundary and re.fullmatch(r'\d{1,3} [.)]', run) is not None
            target = dtoks[last + 1].para if to_next else (out[-1][2] if out else 0)
            for j in keep:
                t = ptoks[j]
                first_of_new = to_next and j == keep[0]
                emit(t.text, '' if first_of_new else ((norm_ws(t.ws) if not t.lb else ' ') if j != keep[0] or out else ''),
                     target, t.para)
            words = [w for j in keep for w in re.findall(r'\w+', A.tr(ptoks[j].text).lower())]
            inserted_words.extend(words)
            emitted_pdf.update(idx)
            log.setdefault('restored', []).append({'db_para': rows[target][1], 'text': ' '.join(ptoks[j].text for j in keep)})
            ch['text_restored'] += 1
            return
        if len(idx) == 1 and texts[0] in DASHES:
            if nxt is not None and nxt.lb and prev[-1:].isalpha() and nxt.text[:1].isalpha():
                # word cut by a hyphen at a line end (here: across a page break)
                pending_join[0] = True
                if not known(prev + nxt.text, lang):
                    emit(texts[0], '', out[-1][2] if out else 0, ptoks[idx[0]].para)
                    pending_join[0] = True
                    ch['hyphen_kept'] += 1
                else:
                    ch['hyphen_joined'] += 1
            else:
                emit(texts[0], norm_ws(ptoks[idx[0]].ws) if not ptoks[idx[0]].lb else ' ',
                     out[-1][2] if out else 0, ptoks[idx[0]].para)
                ch['dash_restored'] += 1
            emitted_pdf.update(idx)
            return
        if kind == 'branham' and len(idx) == 2 and re.fullmatch(r'\d{1,3}', texts[0]) and texts[1] == '.':
            for j in idx:
                emit(ptoks[j].text, norm_ws(ptoks[j].ws) if not ptoks[j].lb else ' ',
                     out[-1][2] if out else 0, ptoks[j].para)
            inserted_words.append(texts[0])
            emitted_pdf.update(idx)
            ch['number_restored'] += 1
            return
        ch['pdf_only_not_added'] += 1
        if os.environ.get('MF_COLLECT'):
            k = ptok_line[idx[0]] if idx[0] < len(ptok_line) else -1
            log.setdefault('pdf_only', []).append({
                'text': ' '.join(texts), 'db_para': rows[out[-1][2]][1] if out else rows[0][1],
                'before': ' '.join(t[0] for t in out[-8:]),
                'line': lines[k].strip() if k >= 0 else '',
                'page_edge': k >= 0 and any('\f' in lines[x] for x in range(max(0, k - 3), min(len(lines), k + 4))),
                'line_repeats': k >= 0 and sum(1 for x in lines if x.strip() == lines[k].strip()) >= 2})

    def replace_ops(i1, i2, j1, j2):
        di = sorted({ua[k][1] for k in range(i1, i2)} - emitted_db)
        pj = sorted({ub[k][1] for k in range(j1, j2)} - emitted_pdf)
        dk = ''.join(A.tr(dtoks[i].text) for i in di)
        pk = ''.join(A.tr(ptoks[j].text) for j in pj)
        strip = lambda x: re.sub('[-]', '', x)
        same_para = di and len({dtoks[i].para for i in di}) == 1
        if di and pj and same_para and strip(dk) == strip(pk) and WORDCH.search(dk):
            nd, np_ = dk.count('-'), pk.count('-')
            dwords = [dtoks[i].text for i in di if WORDCH.search(dtoks[i].text)]
            pwords = [ptoks[j].text for j in pj if WORDCH.search(ptoks[j].text)]
            use_pdf = False
            if np_ > nd:
                line_end = any(ptoks[j].text in DASHES and j + 1 < len(ptoks) and ptoks[j + 1].lb for j in pj)
                use_pdf = not (line_end and all(known(w, lang) for w in dwords))
                if use_pdf:
                    ch['dash_restored'] += 1
            elif np_ == nd and len(pwords) != len(dwords):
                if all(known(w, lang) for w in pwords) and not all(known(w, lang) for w in dwords):
                    use_pdf = True
                    ch['words_split_or_joined'] += 1
            if use_pdf:
                first = True
                for j in pj:
                    t = ptoks[j]
                    if first:
                        ws = norm_ws(dtoks[di[0]].ws) if not dtoks[di[0]].lb else ' '
                    else:
                        ws = choose_ws(out[-1][0] if out else '', t.text, '', t.ws, lang)
                    emit(t.text, ws, dtoks[di[0]].para, t.para)
                    first = False
                emitted_db.update(di); emitted_pdf.update(pj)
                last_pdf_para[0] = ptoks[pj[-1]].para
                return
        # otherwise: database text stays, except what drop_run removes; PDF side may add a number or dash
        before = len(out)
        delete_ops(i1, i2)
        if len(out) == before:
            insert_ops(j1, j2)
        else:
            ch['kept_database_text'] += 1

    for op, i1, i2, j1, j2 in ops:
        if op == 'equal':
            for k in range(i2 - i1):
                ia, pa = ua[i1 + k][1], ua[i1 + k][2]
                ib, pb = ub[j1 + k][1], ub[j1 + k][2]
                if ia in emitted_db and ib in emitted_pdf:
                    continue
                a, b = dtoks[ia], ptoks[ib]
                last_pdf_para[0] = b.para
                if ib in emitted_pdf:          # rest of a '…' already written
                    emitted_db.add(ia)
                    continue
                if ia in emitted_db:
                    emitted_pdf.add(ib)
                    continue
                if pa > 0 and pb == 0 and b.text != a.text:
                    # the database has '...' where the PDF has '…': written once, from the PDF
                    pass
                prev = out[-1][0] if out else ''
                nxt_text = ptoks[ib + 1].text if ib + 1 < len(ptoks) else ''
                prev2 = out[-2][0] if len(out) > 1 else ''
                ws = choose_ws(prev, b.text, a.ws if not a.lb else ' ', b.ws, lang, nxt_text, prev2)
                if prev == ',' and prev2[-1:].isdigit() and re.fullmatch(r'\d{3}', b.text) and norm_ws(a.ws) == ' ' and ws == '':
                    ch['number_space_removed'] += 1
                if b.text != a.text:
                    ch['typography'] += 1
                if norm_ws(a.ws if not a.lb else ' ') != ws and out and out[-1][2] == a.para:
                    ch['spacing'] += 1
                    if len(log.setdefault('spacing_samples', [])) < 40:
                        nxt = ptoks[ib + 1].text if ib + 1 < len(ptoks) else ''
                        log['spacing_samples'].append([prev[-8:], repr(ws), b.text + ' ' + nxt])
                emit(b.text, ws, a.para, b.para)
                emitted_db.add(ia); emitted_pdf.add(ib)
                # a DB '...' aligned to a PDF '…': the other two DB dots are consumed by the same PDF token
        elif op == 'delete':
            delete_ops(i1, i2)
        elif op == 'insert':
            insert_ops(j1, j2)
        else:
            replace_ops(i1, i2, j1, j2)

    # ---------- paragraphs
    def root(p):
        while p in merge:
            p = merge[p]
        return p
    agree = sum(1 for t in out if t[3] is not None and t[3] > 0 and rows[t[2]][1] == pp[t[3]][0])
    aligned = sum(1 for t in out if t[3] is not None and t[3] > 0)
    complete = kind == 'branham' and pnums and pnums == list(range(1, len(pnums) + 1))
    # Numbering is taken from the PDF only for the defect seen in the audit (French sermons whose
    # questions were numbered by the import): complete printed numbering 1..N and no prose before 1.
    front = ' '.join(A.PRIVATE.sub('', l) for l, furn in pp[0][1] if not furn) if pp and pp[0][0] is None else ''
    words = lambda t: re.findall(r'\w+', A.tr(t).lower())
    # the sermon title printed before paragraph 1 is a heading, not a paragraph
    title_front = bool(words(front)) and len(words(front)) <= 15 and set(words(front)) <= set(words(title))
    prologue = bool(words(front)) and not title_front
    recut = allow_recut and kind == 'branham' and lang == 'fr' and aligned and agree < 0.995 * aligned
    if recut and (not complete or prologue or len(pnums) < max(2, 0.5 * len(rows))):
        log['numbering_unverifiable'] = True
        recut = False
    log['recut'] = bool(recut)
    groups = collections.OrderedDict()
    cur_pdf = None
    removed_words = collections.Counter()
    for text, ws, pdb, ppdf in out:
        if recut:
            if ppdf == 0 and title_front:
                removed_words.update(words(text))
                ch['title_paragraph_removed'] += 1
                continue
            if ppdf is not None and ppdf > 0:
                cur_pdf = ppdf
            key = cur_pdf if cur_pdf is not None else 1
        else:
            key = root(pdb)
        g = groups.setdefault(key, {'parts': [], 'db': pdb})
        g['parts'].append((text, '' if not g['parts'] else (ws if ws else '')))
    removed_numbers = removed_words
    newp = []
    for pos, (key, g) in enumerate(groups.items()):
        text = ''.join(w + t for t, w in g['parts']).strip()
        if not text or not WORDCH.search(text):
            if text:
                ch['paragraph_without_words_dropped'] += 1
            continue
        number = pp[key][0] if recut else (rows[key][1] if kind == 'branham' else None)
        newp.append({'number': number, 'text': text, 'page': rows[g['db']][3]})
    if kind == 'plain':
        for k, p in enumerate(newp, 1):
            p['number'] = k
    if recut:
        # the printed number of the next paragraph is structure: never left at the end of the text
        for k in range(len(newp) - 1):
            tail = ' %d' % newp[k + 1]['number']
            if newp[k]['text'].endswith(tail):
                newp[k]['text'] = newp[k]['text'][:-len(tail)].rstrip()
                removed_numbers[tail.strip()] += 1
                ch['printed_number_removed_from_text'] += 1
        first = lambda t: re.findall(r'\w+', A.tr(t).lower())[:3]
        printed = {num: first(' '.join(l for l, furn in pl if not furn).lstrip().removeprefix(str(num)))
                   for num, pl in pp[1:]}
        bad_start = [q['number'] for q in newp[1:] if first(q['text']) != printed.get(q['number'])]
        if len(newp) != len(pnums) or bad_start:
            op, retry = fix_doc(con, sid, allow_recut=False)
            retry['recut_rejected'] = f'{len(newp)}/{len(pnums)} paragraphs, starts differ at {bad_start[:5]}'
            return op, retry
    # a paragraph cut by a page number or a printer mark is joined again: those merges are expected
    explained = ch['page_number_cut'] + ch['printer_mark'] + ch['paragraph_without_words_dropped']
    if not recut and len(newp) < len(rows) - explained - max(5, 0.05 * len(rows)):
        log['reject'] = f'too many paragraphs merged ({len(rows)} -> {len(newp)})'
        return None, log
    numbers = [p['number'] for p in newp]
    if len(set(numbers)) != len(numbers):
        log['reject'] = 'duplicate paragraph numbers'
        return None, log
    # ---------- word check against the stored text
    old_words = [w for i, t in enumerate(dtoks) if i not in dropped_idx for w in re.findall(r'\w+', A.tr(t.text).lower())]
    new_words = re.findall(r'\w+', A.tr(' '.join(p['text'] for p in newp)).lower())
    added = collections.Counter(inserted_words)
    bad = []
    sm = difflib.SequenceMatcher(None, old_words, new_words, autojunk=False)
    regions = []                                   # changes separated by at most 2 equal words are one change
    for op, i1, i2, j1, j2 in sm.get_opcodes():
        if op == 'equal':
            if regions and i2 - i1 <= 2:
                regions[-1][4] = True
            elif regions:
                regions[-1][4] = False
            continue
        if regions and regions[-1][4]:
            regions[-1][1], regions[-1][3] = i2, j2
            regions[-1][4] = False
        else:
            regions.append([i1, i2, j1, j2, False])
    for i1, i2, j1, j2, _ in regions:
        o, n = old_words[i1:i2], new_words[j1:j2]
        if ''.join(o) == ''.join(n):
            continue                               # same letters: words split or joined
        if not n and not (collections.Counter(o) - removed_numbers):
            removed_numbers -= collections.Counter(o)
            continue                               # a paragraph number printed by the import inside the text
        if not o and not (collections.Counter(n) - added):
            added -= collections.Counter(n)
            continue                               # a number restored from the PDF
        bad.append((' '.join(o)[:60], ' '.join(n)[:60]))
    if bad:
        log['reject'] = 'word check'
        log['bad'] = bad[:5]
        return None, log
    total = max(1, len(old_words))
    if sum(len(re.findall(r'\w+', A.tr(t))) for t in dropped_words) > 0.03 * total + 10:
        log['reject'] = 'too much removed'
        return None, log
    old = [(r[1], r[2]) for r in rows]
    new = [(p['number'], p['text']) for p in newp]
    log['paragraphs_before'], log['paragraphs_after'] = len(old), len(new)
    log['paragraph_texts_changed'] = sum(1 for o, n in zip(old, new) if o != n) + abs(len(old) - len(new))
    if old == new:
        return None, log
    return {'op': 'sermon', 'sermonId': sid, 'expectedIds': [r[0] for r in rows], 'paragraphs': newp}, log


def main():
    os.makedirs(A.TMP, exist_ok=True)
    if sys.argv[1] == 'vocab':
        build_vocab(); return
    con = sqlite3.connect(f'file:{DB}?mode=ro&immutable=1', uri=True)
    ids = [int(x) for x in sys.argv[2:]] or [r[0] for r in con.execute("select Id from Sermons order by Id")]
    corr_path = os.path.join(OUT, 'corrections.jsonl' if len(sys.argv) == 2 else 'corrections-test.jsonl')
    log_path = os.path.join(OUT, 'log.jsonl' if len(sys.argv) == 2 else 'log-test.jsonl')
    done = set()
    if len(sys.argv) == 2 and os.path.exists(log_path):
        done = {json.loads(l)['id'] for l in open(log_path, encoding='utf-8')}
    mode = 'a' if len(sys.argv) == 2 else 'w'
    with open(corr_path, mode, encoding='utf-8') as fc, open(log_path, mode, encoding='utf-8') as fl:
        for k, sid in enumerate(ids):
            if sid in done:
                continue
            try:
                op, log = fix_doc(con, sid)
            except Exception as e:
                op, log = None, {'id': sid, 'error': repr(e)}
            if op:
                fc.write(json.dumps(op, ensure_ascii=False) + '\n'); fc.flush()
            log['changes'] = dict(log.get('changes', {}))
            fl.write(json.dumps(log, ensure_ascii=False) + '\n'); fl.flush()
            if k % 25 == 0 or len(ids) < 30:
                print(k + 1, len(ids), sid, log.get('code'), log.get('skip') or log.get('reject') or log.get('error') or log['changes'], flush=True)


if __name__ == '__main__':
    main()
