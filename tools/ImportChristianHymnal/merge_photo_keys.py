import json,glob,re
songs={s['number']:s for s in json.load(open(r'E:\Cache\mf\hymnal\pdf-songs.json',encoding='utf-8'))}
seen={}
for f in sorted(glob.glob(r'E:\Cache\mf\hymnal\photos-*.json')):
    for e in json.load(open(f,encoding='utf-8')):
        seen.setdefault(e['number'],[]).append(e)
valid=re.compile(r'^[A-G](b|#)?m?$')
keys={}; unsure={}; none_printed=[]; conflicts={}; diffs={}; partial={}
for n,es in sorted(seen.items()):
    sure={e['key'] for e in es if e.get('key') and e.get('key_confidence')=='sure'}
    # 173: "Eb" on the blurred spread (10.47.59), "Bb" on the sharp close-up (1.13.54), checked by eye: Bb.
    if n==173 and sure=={'Bb','Eb'}: sure={'Bb'}; conflicts[n]='Bb on the sharp close-up 1.13.54 PM, Eb read on the blurred 10.47.59 AM: Bb kept'
    if len(sure)>1: conflicts[n]=sorted(sure)
    elif len(sure)==1:
        k=sure.pop()
        if valid.match(k): keys[n]=k
        else: unsure[n]=f'odd key text {k!r}'
    else:
        u=[(e.get('key'),e.get('key_note','')) for e in es if e.get('key')]
        if u: unsure[n]='; '.join(f'{k} ({note})' for k,note in u)
        elif any('no key' in (e.get('key_note') or '').lower() or 'not printed' in (e.get('key_note') or '').lower() or 'no key' in (e.get('not_checked') or '').lower() for e in es) : none_printed.append(n)
        else: unsure[n]='not visible: '+' / '.join(e.get('key_note','') for e in es)
    for e in es:
        for d in e.get('differences',[]): diffs.setdefault(n,[]).append(d)
        if e.get('checked')!='full': partial.setdefault(n,[]).append(e.get('not_checked',''))
    full=any(e.get('checked')=='full' for e in es)
    if full: partial.pop(n,None)
unseen=[n for n in songs if n not in seen]
out=dict(keys=keys,unsure=unsure,none_printed=none_printed,conflicts=conflicts,differences=diffs,partial=partial,unseen=unseen,
         titles={n:[e['title'] for e in es] for n,es in seen.items()})
json.dump(out,open(r'E:\Cache\mf\hymnal\keys.json','w',encoding='utf-8'),ensure_ascii=False,indent=1)
print('songs seen',len(seen),'keys',len(keys),'unsure',unsure,'none',none_printed,'conflicts',conflicts)
print('partial',partial)
print('unseen',len(unseen))
for n,d in diffs.items(): print(n,songs[n]['title'],d)
