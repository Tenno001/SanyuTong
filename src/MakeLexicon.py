"""Rebuild Wide.tsv from jieba/dict.txt and the supplied simplified Rime lexicon.
Requires pypinyin 0.55.0 only on the build machine. No user data or network.
Usage: python MakeLexicon.py path/to/dict.txt output.tsv
"""
from pathlib import Path
from collections import defaultdict, Counter
from hashlib import sha256
from functools import lru_cache
import re,sys
from pypinyin import lazy_pinyin, Style
from pypinyin.constants import PHRASES_DICT

root=Path(__file__).resolve().parents[1]
raw=Path(sys.argv[1]).read_bytes()
assert sha256(raw).hexdigest()=='7197c3211ddd98962b036cdf40324d1ea2bfaa12bd028e68faa70111a88e12a8'
entries=defaultdict(dict)
base=set(); syllables=set(); chars=set()
for row in (root/'Rime'/'pinyin_simp.dict.yaml').read_text(encoding='utf-8-sig').splitlines():
    fields=row.split('\t')
    if len(fields)!=3 or not fields[2].isdigit():continue
    w,sp,weight=fields
    if not re.fullmatch('[a-z]+( [a-z]+)*',sp):continue
    entries[sp][w]=max(int(weight),entries[sp].get(w,0));base.add(w)
    if len(w)==1: chars.add(w);syllables.add(sp)
@lru_cache(None)
def spell(c):return lazy_pinyin(c,style=Style.NORMAL)[0]
readings=defaultdict(list)
for w in PHRASES_DICT:
    if len(w)>1 and len(w)<=8:readings[w[0]].append(len(w))
lengths={c:sorted(set(ll),reverse=True) for c,ll in readings.items()}
def phonetic(w):
    a=[];k=0
    while k<len(w):
        for n in lengths.get(w[k],()):
            if k+n<=len(w) and w[k:k+n] in PHRASES_DICT:
                a.extend(lazy_pinyin(w[k:k+n],style=Style.NORMAL)); k+=n; break
        else:a.append(spell(w[k])); k+=1
    return a
for row in raw.decode('utf-8-sig').splitlines():
    w,n,*_=row.split(' ')
    if w in base or not re.fullmatch('[\u3400-\u9fff]{1,8}',w):continue
    a=phonetic(w)
    if len(a)!=len(w) or not all(p in syllables for p in a):continue
    sp=' '.join(a);entries[sp][w]=max(entries[sp].get(w,0),int(n))
# Include additional BMP CJK readings absent in the original dictionary, below common entries.
for cp in range(0x3400,0xa000):
    c=chr(cp)
    if c in chars:continue
    p=spell(c)
    if p in syllables:entries[p].setdefault(c,0)
# Group by full spelling; keep a single row per segmentation. Store in rank order.
rows=[];buckets=Counter();whole=set();single=set();many=set();codes=set()
for sp,lex in entries.items():
    key=sp.replace(' ','');ordered=sorted(lex,key=lambda w:(-lex[w],w));buckets[key]+=len(ordered)
    whole.update(lex)
    for w in lex:
        if len(w)==1:single.add(w);codes.add(sp)
        else:many.add(w)
    rows.append((key,sp,' '.join(ordered),max(lex.values())))
rows.sort(key=lambda t:(t[0],-t[3],t[1]))
out=Path(sys.argv[2]); assert not out.exists()
with out.open('x',encoding='utf-8',newline='\n') as f:
    for key,sp,words,score in rows:f.write(f'{key}\t{sp}\t{score}\t{words}\n')
print('base',len(base),'total unique',len(whole),'single',len(single),'phrases',len(many),'syllables',len(codes),'unique keys',len(buckets),'max bucket',buckets.most_common(5))
for sp in ['yu','shi','li','zhang','xian','xi an','you xi','yu mao','yu e','yu tang','zhong guo','yin hang','yu mao qiu','ji suan ji','shen du xue xi']:
    v=entries.get(sp,{});print(sp,len(v),','.join(sorted(v,key=lambda w:-v[w])[:16]))
print('file bytes',out.stat().st_size,'sha256',sha256(out.read_bytes()).hexdigest())
