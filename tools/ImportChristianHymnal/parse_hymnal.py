# Reads The Christian Hymnal v4.pdf into songs: number, title, stanzas (verse / chorus) by line gaps.
import json, re, sys, pdfplumber
src = r'E:\The christian hymnal\The Christian Hymnal v4.pdf'
pdf = pdfplumber.open(src)
head = re.compile(r'^(\d{1,3})\s+(\S.*)$')
items = []  # (page, x, top, gap, text)
for pi, page in enumerate(pdf.pages, 1):
    prev = None
    for l in page.extract_text_lines():
        t = l['text'].strip()
        if not t:
            continue
        # page number footer: a lone number low on the page
        if re.fullmatch(r'\d{1,3}', t) and l['top'] > 700:
            continue
        # running header on a continuation page: "3 – THEY COME (suite)"
        if prev is None and re.fullmatch(r'\d{1,3}\s+\W\s+.+\(suite\)', t):
            continue
        gap = None if prev is None else l['top'] - prev
        prev = l['top']
        items.append(dict(page=pi, x=round(l['x0']), top=l['top'], gap=gap, text=t,
                          size=round(l['chars'][0]['size'], 1), font=l['chars'][0]['fontname']))
# header font: the font of "1 ONLY BELIEVE"
hfont = items[0]['font']; hsize = items[0]['size']
songs = []
cur = None
for it in items:
    m = head.match(it['text'])
    if m and it['font'] == hfont and it['size'] == hsize:
        cur = dict(number=int(m.group(1)), title=m.group(2).strip(), page=it['page'], stanzas=[])
        songs.append(cur); stanza = None; continue
    if cur is None:
        continue
    if it['text'].upper() == 'CHORUS':
        stanza = dict(kind='chorus', lines=[], x=None); cur['stanzas'].append(stanza); continue
    newpage = it['gap'] is None
    newstanza = stanza is None or (it['gap'] is not None and it['gap'] > 14.5)
    # leaving an indented chorus back to the margin starts a verse
    if stanza is not None and stanza['kind'] == 'chorus' and stanza['lines'] and stanza['x'] is not None and it['x'] < stanza['x'] - 10:
        newstanza = True
    if newpage and stanza is not None:
        first_chorus = next((st for st in cur['stanzas'] if st['kind'] == 'chorus'), None)
        if stanza['kind'] == 'chorus' and first_chorus is not None and stanza is not first_chorus and len(stanza['lines']) >= len(first_chorus['lines']):
            newstanza = True  # the chorus ended at the foot of the page
            cur.setdefault('page_breaks', []).append('after chorus')
        else:
            newstanza = False  # the stanza goes on over the page
            stanza['crosses_page'] = True
    if newstanza:
        stanza = dict(kind='verse', lines=[], x=None); cur['stanzas'].append(stanza)
    if stanza['x'] is None:
        stanza['x'] = it['x']
    stanza['lines'].append(it['text'])
for s in songs:
    for st in s['stanzas']:
        st.pop('x', None)
    s['stanzas'] = [st for st in s['stanzas'] if st['lines']]
json.dump(songs, open(r'E:\Cache\mf\hymnal\pdf-songs.json', 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
nums = [s['number'] for s in songs]
print('songs', len(songs), 'first', nums[:5], 'last', nums[-3:])
print('missing', [n for n in range(1, max(nums)+1) if n not in nums])
print('dupes', sorted({n for n in nums if nums.count(n) > 1}))
print('not increasing', [(a, b) for a, b in zip(nums, nums[1:]) if b <= a])
