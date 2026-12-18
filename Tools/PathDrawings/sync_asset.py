import re,sys
which=sys.argv[1]  # lodge|map
p='Assets/_Game/Data/GameBalance.asset'
raw=open(p,'rb').read().decode('utf-8'); nl='\r\n' if '\r\n' in raw else '\n'
t=raw.replace('\r\n','\n')
src=open('Assets/_Game/Scripts/BeaverPaths.cs',encoding='utf-8').read()
cls='LodgePathDefaults' if which=='lodge' else 'MapPathDefaults'
a=src.index('public static class '+cls); b=src.index('public static PathSpot[]',a)
blk=src[a:b]
nodes=re.findall(r'new PathNode\("(\w+)", ([\d.\-]+)f, ([\d.\-]+)f\)',blk)
edges=re.findall(r'new PathEdge\("([\w:]+)", "([\w:]+)"\)',blk)
num=lambda x:'%g'%float(x)
name='lodgePaths' if which=='lodge' else 'mapPaths'
nxt='    doors:' if which=='lodge' else '    lodgeDoors:'
i=t.index('  %s:\n    nodes:\n'%name); j=t.index(nxt,i)
new='  %s:\n    nodes:\n'%name
for n in nodes: new+='    - id: %s\n      x: %s\n      y: %s\n'%(n[0],num(n[1]),num(n[2]))
new+='    edges:\n'
for e in edges: new+='    - a: %s\n      b: %s\n'%e
t=t[:i]+new+t[j:]
open(p,'wb').write(t.replace('\n',nl).encode('utf-8')); print(len(nodes),len(edges))
