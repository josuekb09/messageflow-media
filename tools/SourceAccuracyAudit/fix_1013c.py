"""Phase 1c (1.0.13): text missing from the database, taken from the source PDFs only.

  truncated  a sermon whose database text stops before the PDF does: the last paragraph is
             completed and the following printed paragraphs are added with their printed numbers
  table      a table whose cells were interleaved line by line (CL-1992-12, CL-2011-05): the same
             words, one paragraph per row (with a rank) or per cell, in the PDF order
  legend     CL-2018-04: the map legend that the PDF font broke into single letters

Words come only from the PDF. A table is rewritten only if its words are exactly the words the
database already holds. Output: "sermon" operations for tools/ApplySourceCorrections and a list of
every addition for proofreading.

  python -I -X utf8 fix_1013c.py truncated <sermonId> ...
  python -I -X utf8 fix_1013c.py tables
"""
import collections, json, os, re, sqlite3, subprocess, sys, html

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import audit_1013 as A
import fix_1013 as F

DB = os.environ.get('MF_DB', r"E:\Cache\mf\fix-1.0.13\messageflow.db")
OUT = os.environ.get('MF_FIX_OUT', r"E:\Cache\mf\fix-1c")
A.TMP = os.path.join(OUT, 'tmp')
F.OUT = OUT
W = lambda t: re.findall(r'\w+', A.tr(t).lower())


def connect():
    return sqlite3.connect(f'file:{DB}?mode=ro&immutable=1', uri=True)


def pdf_path(src):
    return re.sub(r'^[Dd]:', 'E:', src)


def join_lines(lines, lang):
    """PDF lines of one paragraph as one text: a hyphen at a line end joins a known word."""
    text = ''
    for raw in lines:
        l = re.sub(r'[ \t]+', ' ', F.clean_raw(raw)).strip()
        if not l:
            continue
        if not text:
            text = l
            continue
        m = re.search(r'(\w+)-$', text)
        first = re.match(r'\w+', l)
        if m and first and l[:1].isupper():
            text += l  # "Ecuador-" / "Colombia": a compound split at the line end keeps its hyphen
        elif m and first and l[:1].islower():
            joined = m.group(1) + first.group(0)
            text = text[:-1] + l if F.known(joined, lang) else text + l
        elif text[-1:] in '\u2014\u2013':
            text += l
        else:
            text += ' ' + l
    return text


def numbered_paragraphs(path, lang):
    """{printed number: text} of a numbered sermon PDF, page furniture left out."""
    A.CAPS_FURNITURE = True
    lines, _ = A.cut_trailer(A.pdf_text(path).split('\n'))
    pp = A.pdf_paragraphs(lines, 'branham')
    if len(pp) > 1 and pp[1][0] == 2:
        pp = [[None, [x for x in pp[0][1] if x[1]]], [1, [x for x in pp[0][1] if not x[1]]]] + pp[1:]
    out = {}
    for num, pl in pp:
        if num is None:
            continue
        body = [l for l, furn in pl if not furn]
        if body:
            body[0] = re.sub(r'^\s*%d(?=\s)' % num, '', body[0], count=1)
        out[num] = join_lines(body, lang)
    return out


def tail_after(pdf_text, db_text):
    """The PDF text that follows the last words of db_text, or None if they are not found."""
    last = W(db_text)[-8:]
    words = [(m.start(), m.end()) for m in re.finditer(r'\w+', pdf_text)]
    keys = [A.tr(pdf_text[a:b]).lower() for a, b in words]
    for i in range(len(keys) - len(last), -1, -1):
        if keys[i:i + len(last)] == last:
            end = words[i + len(last) - 1][1]
            return pdf_text[end:]
    return None


def truncated(con, sid, added):
    sid_, code, lang, src = con.execute('select Id, SermonCode, Language, SourceFilePath from Sermons where Id=?', (sid,)).fetchone()
    rows = con.execute('select Id, ParagraphNumber, Text, PageNumber from SermonParagraphs where SermonId=? order by ParagraphNumber, Id', (sid,)).fetchall()
    pdf = numbered_paragraphs(pdf_path(src), lang)
    last_id, last_n, last_text, last_page = rows[-1]
    if last_n not in pdf:
        return None, f'{code}: printed paragraph {last_n} not found'
    rest = tail_after(pdf[last_n], last_text)
    if rest is None:
        return None, f'{code}: end of paragraph {last_n} not found in the PDF'
    paragraphs = [{'number': n, 'text': t, 'page': p} for _, n, t, p in rows]
    rest = rest.strip()
    ending = re.search(r'\W*$', last_text).group(0).strip()
    if ending and rest.startswith(ending):
        rest = rest[len(ending):].strip()  # punctuation the database already ends with
    if rest:
        joiner = '' if rest[:1] in ',.;:!?)\u2026\u201d\u2019\u202f' else ' '
        paragraphs[-1]['text'] = last_text + joiner + rest
        added.append({'code': code, 'paragraph': last_n, 'kind': 'end of paragraph completed', 'text': rest})
    more = sorted(n for n in pdf if n > last_n)
    if more != list(range(last_n + 1, last_n + 1 + len(more))):
        return None, f'{code}: printed numbers after {last_n} are not consecutive: {more[:10]}'
    for n in more:
        paragraphs.append({'number': n, 'text': pdf[n], 'page': last_page})
        added.append({'code': code, 'paragraph': n, 'kind': 'paragraph added', 'text': pdf[n]})
    if not rest and not more:
        return None, f'{code}: nothing missing'
    return {'op': 'sermon', 'sermonId': sid, 'expectedIds': [r[0] for r in rows], 'paragraphs': paragraphs}, None


def raw_text(path):
    return subprocess.run(['pdftotext', '-enc', 'UTF-8', '-raw', path, '-'], capture_output=True).stdout.decode('utf-8').replace('\r\n', '\n')


def layout_text(path):
    return subprocess.run(['pdftotext', '-enc', 'UTF-8', '-layout', path, '-'], capture_output=True).stdout.decode('utf-8').replace('\r\n', '\n')


def between(text, start, end, nth=1):
    i = -1
    for _ in range(nth):
        i = text.index(start, i + 1)
    return text[i:text.index(end, i) + len(end)]


def cells(block):
    """Cells of a -raw block: groups of lines separated by blank lines."""
    return [c for c in (c.strip('\n') for c in re.split(r'\n[ \t\u00a0]*\n', block)) if c.strip()]


REF = re.compile(r'^(?:Isa|Mal|Mic|Dt|Zech|Ps|2Sam|Mt|Mk|Lk|Jn|Acts|Heb|Rev|Joel)\.? ?\d')


def ref_cells(block):
    """Cells that each open with a Bible reference ("Isa 7:14:", "Mk12:10:")."""
    out = []
    for l in block.split('\n'):
        if not l.strip():
            continue
        if REF.match(l.strip()) or not out:
            out.append(l.strip())
        else:
            out[-1] += '\n' + l.strip()
    return out


def despace(line, db_text):
    """A letter-spaced PDF line ("L O R D , a n d") as the database spells the same letters."""
    want = letters(line)
    if not re.fullmatch(r'\s*(\S\s+)+\S?\s*', line) or len(want) < 6:
        return line
    for m in re.finditer(r'\w', db_text):
        got, k = '', m.start()
        while k < len(db_text) and len(got) < len(want):
            got += letters(db_text[k]); k += 1
        if got == want:
            return db_text[m.start():k] + (line.rstrip()[-1] if not line.rstrip()[-1].isalnum() and db_text[k:k + 1] != line.rstrip()[-1] else '')
    return line


def letters(s):
    return re.sub(r'[\W_]', '', A.tr(F.clean_raw(s)).lower())


def cell_text(cell, lang, db_text=''):
    return join_lines([despace(F.clean_raw(l), db_text) for l in cell.split('\n')], lang)


def replace_ranges(con, code, plan, added, kind):
    """plan = [(first, last, new texts)]: those paragraphs are replaced, the others renumbered in order.
    The new text must hold every letter of the paragraphs it replaces; added letters are listed."""
    sid = con.execute('select Id from Sermons where SermonCode=?', (code,)).fetchone()[0]
    rows = con.execute('select Id, ParagraphNumber, Text, PageNumber from SermonParagraphs where SermonId=? order by ParagraphNumber, Id', (sid,)).fetchall()
    for first, last, texts in plan:
        old = ' '.join(r[2] for r in rows if first <= r[1] <= last)
        before, after = collections.Counter(letters(old)), collections.Counter(letters(' '.join(texts)))
        if before - after:
            return None, f'{code} {first}-{last}: database letters not in the PDF text: {dict(before - after)}'
    paragraphs, n = [], 0
    for r in rows:
        hit = [x for x in plan if x[0] <= r[1] <= x[1]]
        if not hit:
            n += 1
            paragraphs.append({'number': n, 'text': r[2], 'page': r[3]})
        elif r[1] == hit[0][0]:
            first, last, texts = hit[0]
            old = ' '.join(x[2] for x in rows if first <= x[1] <= last)
            extra = collections.Counter(letters(' '.join(texts))) - collections.Counter(letters(old))
            added.append({'code': code, 'paragraph': f'{first}-{last} -> {n + 1}-{n + len(texts)}', 'kind': kind,
                          'texts': texts, 'letters_added': ''.join(sorted(extra.elements()))})
            for t in texts:
                n += 1
                paragraphs.append({'number': n, 'text': t, 'page': r[3]})
    return {'op': 'sermon', 'sermonId': sid, 'expectedIds': [r[0] for r in rows], 'paragraphs': paragraphs}, None


def tables(con, added):
    ops, problems = [], []
    path = lambda code: pdf_path(con.execute('select SourceFilePath from Sermons where SermonCode=?', (code,)).fetchone()[0])
    db = lambda code, a, b: ' '.join(t for (t,) in con.execute('select Text from SermonParagraphs p join Sermons s on s.Id=p.SermonId where s.SermonCode=? and ParagraphNumber between ? and ? order by ParagraphNumber', (code, a, b)))

    # CL-1992-12: the PDF prints "Promises" and "Fulfillment" over two columns: one paragraph per pair
    code = 'CL-1992-12'
    raw = raw_text(path(code))
    page2 = between(raw, 'Promises', 'ten thee."')
    left2 = ref_cells(page2[len('Promises'):page2.index('Fulfillment')])
    right2 = ref_cells(page2[page2.index('Fulfillment') + len('Fulfillment'):])
    page3 = ref_cells(between(raw, 'Ps 22:22:', 'see corruption.”'))
    left3, right3 = page3[:len(page3) // 2], page3[len(page3) // 2:]
    pairs = list(zip(left2, right2)) + list(zip(left3, right3))
    if len(left2) != len(right2) or len(left3) != len(right3) or len(pairs) != 20:
        problems.append(f'{code}: cells {len(left2)}/{len(right2)} and {len(left3)}/{len(right3)}')
    else:
        rows_ = [cell_text(a, 'en') + ' \u2014 ' + cell_text(b, 'en') for a, b in pairs]
        smaller = []
        # the pairs printed later in the text, each under its two references
        for (first, last), (start, end) in (((30, 30), ('Isa. 61:', '\nThe last part')), ((32, 32), ('Joel 2:28-32:', '\nThe apostle Peter')),
                                            ((35, 36), ('Mal. 4: 5-6:', '\nAlso the angel'))):
            cs = ref_cells(between(raw, start, end)[:-len(end)])
            if len(cs) != 2:
                problems.append(f'{code} {first}: {len(cs)} cells'); continue
            text = db(code, first, last)
            smaller.append(((first, last), [cell_text(cs[0], 'en', text) + ' \u2014 ' + cell_text(cs[1], 'en', text)]))
        plan = [(12, 27, rows_)] + [(a, b, t) for (a, b), t in smaller]
        op, err = replace_ranges(con, code, plan, added, 'table pairs (Promises \u2014 Fulfillment)')
        ops.append(op) if op else problems.append(err)

    # CL-2011-05: one paragraph per numbered row, the cells in the order the PDF prints them
    code = 'CL-2011-05'
    block = between(raw_text(path(code)), 'Rank Event Location Date Magnitude Comments\n', '1950\n8.6')
    rows_, cur = [], []
    for l in block.split('\n')[1:]:
        if re.fullmatch(r'\d{1,2}\.', l.strip()):
            if cur:
                rows_.append(cur)
            cur = [l.strip()]
        elif l.strip():
            cur.append(l)
    rows_.append(cur)
    texts = [join_lines(r, 'en') for r in rows_]
    if len(texts) != 10:
        problems.append(f'{code}: {len(texts)} rows')
    else:
        op, err = replace_ranges(con, code, [(35, 44, texts)], added, 'table rows (Rank Event Location Date Magnitude Comments)')
        ops.append(op) if op else problems.append(err)

    # CL-2018-04: the map legend, whose letters the database holds scrambled in paragraphs 171-177
    code = 'CL-2018-04'
    block = between(layout_text(path(code)), 'As shown on the left map,', 'in the Holy Land.')
    paras = [p for p in re.split(r'\n[ \t]*\n', block) if p.strip()]
    texts = [join_lines(p.split('\n'), 'en') for p in paras]
    op, err = replace_ranges(con, code, [(171, 177, texts)], added, 'map legend')
    ops.append(op) if op else problems.append(err)
    return ops, problems


def main():
    os.makedirs(A.TMP, exist_ok=True)
    con = connect()
    added, ops, problems = [], [], []
    if sys.argv[1] == 'truncated':
        for sid in map(int, sys.argv[2:]):
            op, err = truncated(con, sid, added)
            if op:
                ops.append(op)
            if err:
                problems.append(err)
    if sys.argv[1] == 'tables':
        ops, problems = tables(con, added)
    name = sys.argv[1]
    with open(os.path.join(OUT, f'corrections-{name}.jsonl'), 'w', encoding='utf-8') as f:
        for op in ops:
            f.write(json.dumps(op, ensure_ascii=False) + '\n')
    json.dump(added, open(os.path.join(OUT, f'added-{name}.json'), 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    print(len(ops), 'operations;', len(added), 'additions')
    for p in problems:
        print('PROBLEM', p)


if __name__ == '__main__':
    main()
