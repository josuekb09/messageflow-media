"""Summary of audit_1013.py results: one table per source/language and examples per kind of difference."""
import collections, json, os, sys

OUT = os.environ.get('MF_AUDIT_OUT', r"E:\Cache\mf\audit-1.0.13")
GROUPS = ['branham-en', 'branham-fr', 'branham-sw', 'frank-en-lit', 'frank-en-retr', 'frank-fr-retr']
CLASSES = ['identical', 'typography', 'line_end', 'page_break', 'spacing', 'words', 'empty']
ISSUES = ['missing', 'merged', 'split', 'extra', 'numbering']


def main():
    out = []
    for g in GROUPS:
        p = os.path.join(OUT, g + '.jsonl')
        if not os.path.exists(p):
            continue
        docs = [json.loads(l) for l in open(p, encoding='utf-8')]
        ok = [d for d in docs if 'error' not in d]
        cls = collections.Counter()
        iss = collections.Counter()
        docs_with = collections.Counter()
        meta = collections.Counter()
        for d in ok:
            cls.update(d['classes'])
            for k, v in d['issues'].items():
                iss[k] += len(v); docs_with[k] += 1
            for k, v in d['meta'].items():
                meta[f'{k}={v}'] += 1
            docs_with['all_identical' if set(d['classes']) <= {'identical'} else 'not_identical'] += 1
        n = sum(cls.values())
        out.append(f'## {g}  (population {docs[0]["population"]}, checked {len(ok)}, errors {len(docs) - len(ok)})')
        out.append(f'paragraphs {n}')
        for c in CLASSES:
            out.append(f'  {c:11} {cls[c]:6}  {100 * cls[c] / max(n, 1):5.1f}%')
        for k in ISSUES:
            out.append(f'  issue {k:9} {iss[k]:5} in {docs_with[k]} docs')
        out.append('  docs fully identical: %d' % docs_with['all_identical'])
        out.append('  meta: ' + ', '.join(f'{k}:{v}' for k, v in sorted(meta.items())))
        for d in docs:
            if 'error' in d:
                out.append(f'  ERROR {d["id"]} {d["error"]}')
        # examples: per class, from different documents
        for c in CLASSES[1:6]:
            shown = 0
            for d in ok:
                for pn, e in d.get('examples', {}).items():
                    if e['class'] == c:
                        out.append(f'  ex {c} [{d["id"]} {d["code"]} §{pn}] DB: {e["db"]!r} | PDF: {e["pdf"]!r}')
                        shown += 1
                        break
                if shown >= 4:
                    break
        for k in ISSUES:
            shown = 0
            for d in ok:
                for v in d['issues'].get(k, [])[:1]:
                    out.append(f'  ex {k} [{d["id"]} {d["code"]}] {json.dumps(v, ensure_ascii=False)}')
                    shown += 1
                if shown >= 4:
                    break
        out.append('')
    text = '\n'.join(out)
    open(os.path.join(OUT, 'summary.txt'), 'w', encoding='utf-8').write(text)
    print(text)


if __name__ == '__main__':
    main()
