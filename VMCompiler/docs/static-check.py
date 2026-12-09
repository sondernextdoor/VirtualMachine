#!/usr/bin/env python3
"""Offline source consistency check; NOT a substitute for dotnet build or native execution."""
from pathlib import Path
import re,sys
root=Path(__file__).resolve().parent.parent
texts={str(p.relative_to(root)):p.read_text() for p in root.rglob('*.cs')}
errors=[]
for file,src in texts.items():
    # Minimal lexical delimiter sanity check: strips strings, comments, and char literals.
    tokens=[];i=0;n=len(src);stack=[]
    while i<n:
        c=src[i];two=src[i:i+2]
        if two=='//':
            j=src.find('\n',i+2);i=n if j<0 else j+1;continue
        if two=='/*':
            j=src.find('*/',i+2)
            if j<0:errors.append(file+': unterminated block comment');break
            i=j+2;continue
        if c in {'"',"'"}:
            start=i;quote=c;i+=1
            # C# interpolated strings still have embedded code, but this check only tests delimiters.
            while i<n:
                if src[i]=='\\':i+=2;continue
                if src[i]==quote:i+=1;break
                i+=1
            else:errors.append(file+f': unterminated literal after offset {start}')
            continue
        if c in '([{': stack.append((c,i))
        if c in ')]}':
            if not stack or '([{'.index(stack[-1][0])!=')]}'.index(c):errors.append(file+f': mismatched {c} offset {i}')
            else:stack.pop()
        i+=1
    if stack:errors.append(file+': unclosed delimiters '+str(stack[-4:]))

# Match every opcode from the uploaded native instruction_set.h against our new assembler map.
header=Path('/mnt/data/instruction_set.h')
if header.exists():
    hs=header.read_text()
    native={k.lower():int(v,16)*(-1 if sign else 1) for k,sign,v in re.findall(r'\b([A-Z][A-Z0-9]*)\s*=\s*(-?)0x([0-9A-Fa-f]+)',hs)}
    asm=texts['src/VMCompiler/Assembly.cs']
    for name,val in native.items():
        if name in ['gra','grb','grc','grd','gre','grf','acc','rr','sp','bp','ic']:
            if name=='ic': actual=-0x7E5130
            else:actual=-0x7E5120-['gra','grb','grc','grd','gre','grf','acc','rr','sp','bp'].index(name)
        else:
            m=re.search(r'\("'+name+r'",\s*(-?)0x([0-9A-Fa-f]+)\)',asm,re.I)
            if not m:errors.append('Missing native opcode '+name);continue
            actual=int(m.group(2),16)*(-1 if m.group(1) else 1)
        if val!=actual:errors.append(f'{name}: native {val} vs compiler {actual}')
    print(f'Checked {len(native)} native opcode values against compiler assembler')
print(f'Checked {len(texts)} C# files for lexical delimiter consistency')
if errors:
    print('\n'.join('ERROR: '+e for e in errors));sys.exit(1)
print('Static checks passed (C# compilation and native VM execution still require Windows/.NET)')
