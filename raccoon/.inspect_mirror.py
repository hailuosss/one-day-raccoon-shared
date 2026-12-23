import re, json

s = open("Assets/Scenes/Opening.unity", encoding="utf-8", newline="").read()
docs = [d for d in re.split(r"(?=^--- !u!)", s, flags=re.M) if d.startswith("--- !u!")]
byid = {}
for d in docs:
    m = re.match(r"--- !u!(\d+) &(\d+)", d)
    byid[m.group(2)] = (int(m.group(1)), d)

def name_of(gid):
    return re.search(r"^  m_Name: (.*)$", byid[gid][1], re.M).group(1)

mgr = byid["1461718528"][1]
m = re.search(r"^  mirrorShot:\n(.*?)(?=^  [A-Za-z0-9_]+:|\Z)", mgr, re.M | re.S)
blk = m.group(1)
print("=== mirrorShot.lines current order ===")
for i, tid in enumerate(re.findall(r"^    - label: \{fileID: (\d+)\}", blk, re.M)):
    d = byid[tid][1]
    g = re.search(r"^  m_GameObject: \{fileID: (\d+)\}", d, re.M).group(1)
    mt = re.search(r"^  m_Text: (.*)$", d, re.M).group(1)
    try:
        t = json.loads(mt)
    except Exception:
        t = mt
    pos = None
    for rid, (cls, rd) in byid.items():
        if cls == 224 and ("m_GameObject: {fileID: %s}" % g) in rd:
            p = re.search(r"^  m_AnchoredPosition: \{x: ([-\d.]+), y: ([-\d.]+)\}", rd, re.M)
            pos = (p.group(1), p.group(2)) if p else None
            break
    print(i + 1, tid, name_of(g), pos, repr(t))

print()
print("=== all Text objects in scene ===")
for tid, (cls, d) in byid.items():
    if cls == 114 and re.search(r"^  m_Text:", d, re.M):
        g = re.search(r"^  m_GameObject: \{fileID: (\d+)\}", d, re.M).group(1)
        mt = re.search(r"^  m_Text: (.*)$", d, re.M).group(1)
        try:
            t = json.loads(mt)
        except Exception:
            t = mt
        print(tid, name_of(g), repr(t))
