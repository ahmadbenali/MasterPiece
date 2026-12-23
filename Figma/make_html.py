import json,base64,io,os
from PIL import Image
links=json.load(open('links.json'))
M='../Mockups/'
screens={}
for f in sorted(os.listdir(M)):
    if not f.endswith('.png'):continue
    n=f[:-4];im=Image.open(M+f).convert('RGB');b=io.BytesIO();im.save(b,'WEBP',quality=82,method=4)
    screens[n]={'w':im.width,'h':im.height,'img':'data:image/webp;base64,'+base64.b64encode(b.getvalue()).decode(),'links':links.get(n,{}).get('links',[])}
tpl=open('viewer.template.html',encoding='utf8').read()
open('prototype.html','w',encoding='utf8').write(tpl.replace('__DATA__',json.dumps(screens)))
print(os.path.getsize('prototype.html')/1e6,'MB')
