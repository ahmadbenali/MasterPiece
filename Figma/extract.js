const puppeteer=require('puppeteer-core');const fs=require('fs');const path=require('path');
const root=path.resolve(__dirname,'..');const mk=fs.readdirSync(root+'/Mockups').filter(f=>f.endsWith('.png'));
const names=new Set(mk.map(f=>f.replace('.png','')));
(async()=>{
const b=await puppeteer.launch({executablePath:'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',headless:true});
const out={};
for(const f of mk){
 const [,dir,page,kind]=f.replace('.png','').split('__');
 const file=`${root}/FrontEnd/html/${dir}/${page}.html`;if(!fs.existsSync(file))continue;
 const w=kind==='mobile'?390:(process.env.W?+process.env.W:1440);
 const p=await b.newPage();await p.setViewport({width:w,height:900});
 await p.goto(require('url').pathToFileURL(file).href,{waitUntil:'load'}).catch(()=>{});
 await new Promise(r=>setTimeout(r,400));
 const links=await p.evaluate(()=>[...document.querySelectorAll('a[href]')].map(a=>{const r=a.getBoundingClientRect();const cs=getComputedStyle(a);
  if(r.width<4||r.height<4||cs.visibility==='hidden'||cs.display==='none')return null;
  const u=new URL(a.href);return {x:Math.round(r.left+scrollX),y:Math.round(r.top+scrollY),w:Math.round(r.width),h:Math.round(r.height),href:u.protocol==='file:'?decodeURIComponent(u.pathname):null}}).filter(Boolean));
 const H=await p.evaluate(()=>document.documentElement.scrollHeight);
 const res=[];
 for(const l of links){if(!l.href)continue;const m=l.href.match(/FrontEnd\/html\/([^/]+)\/([^/]+)\.html$/i);if(!m)continue;
  const t=`html__${m[1]}__${m[2]}__${kind}`;if(!names.has(t)||t===f.replace('.png',''))continue;
  res.push({x:l.x,y:l.y,w:l.w,h:l.h,target:t});}
 out[f.replace('.png','')]={h:H,links:res};await p.close();
}
fs.writeFileSync('links.json',JSON.stringify(out,null,1));
console.log(Object.keys(out).length,'frames',Object.values(out).reduce((a,v)=>a+v.links.length,0),'links');
await b.close();})();
