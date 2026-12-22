import re

def parse(p):
    s = open(p, encoding='utf-8').read()
    docs, starts = {}, []
    for m in re.finditer(r'^--- !u!(\d+) &(\d+)\n', s, re.M):
        docs[m.group(2)] = (int(m.group(1)), m.start())
        starts.append(m.start())
    def block(fid):
        t, pos = docs[fid]
        n = min([q for q in starts if q > pos] or [len(s)])
        return t, s[pos:n]
    return s, docs, block

s2, d2, b2 = parse('Assets/Scenes/new and buy 2.unity')
s1, d1, b1 = parse('Assets/Scenes/new and buy 1.unity')

# Collect all docs referenced by card cd subtree
roots = ['1179036933', '229063736', '502604154']
go_of = {}
for fid in roots:
    t, b = b2(fid)
    g = re.search(r'm_GameObject: \{fileID: (\d+)\}', b)
    if g:
        go_of[fid] = g.group(1)

allids = set()
for fid in roots:
    allids.add(fid)
    go = go_of.get(fid)
    if go:
        allids.add(go)
        t, gb = b2(go)
        for c in re.findall(r'component: \{fileID: (\d+)\}', gb):
            allids.add(c)
print('card cd docs:', sorted(allids, key=int))
print('collisions with day1:', sorted([i for i in allids if i in d1], key=int))

for fid in sorted(allids, key=int):
    t, b = b2(fid)
    print('\n---', fid, 'type', t)
    print(b.rstrip()[:900])

# Manager component fileID in each shop scene
guid = None
for fid in d2:
    t, b = b2(fid)
    if t == 114 and 'm_Script: {fileID: 11500000, guid:' in b:
        g = re.search(r'm_Script: \{fileID: 11500000, guid: ([a-f0-9]{32})', b)
        if g and g.group(1) == 'fe87c0e1cc204ed48ad3b37840f39efc':
            pass
for p, docs, block in [('day1', d1, b1), ('day2', d2, b2)]:
    for fid in docs:
        t, b = block(fid)
        if t == 114 and 'nextDay:' in b:
            print('\n', p, 'manager component', fid)

# shop children list day1
t, b = b1('674808110')
print('\nday1 shop children section:')
print(b[b.find('m_Children'):b.find('m_Father')])
