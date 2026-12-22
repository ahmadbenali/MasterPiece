const puppeteer=require('puppeteer-core'),fs=require('fs'),path=require('path'),{pathToFileURL}=require('url');
const root=path.resolve(__dirname,'..'),out=process.argv[2];
const mime={'.svg':'image/svg+xml','.png':'image/png','.jpg':'image/jpeg','.jpeg':'image/jpeg','.webp':'image/webp','.woff2':'font/woff2','.woff':'font/woff','.gif':'image/gif'};
const cache={};
function dataUri(p){if(cache[p]!==undefined)return cache[p];let r=null;try{const e=path.extname(p).toLowerCase();if(mime[e]&&fs.existsSync(p)){const b=fs.readFileSync(p);if(b.length<1.5e6)r=`data:${mime[e]};base64,${b.toString('base64')}`}}catch(_){}return cache[p]=r}
function inlineCss(css,dir){return css.replace(/url\((['"]?)(?!data:|#|https?:)([^'")]+)\1\)/g,(m,q,u)=>{const d=dataUri(path.resolve(dir,u.split('?')[0].split('#')[0]));return d?`url("${d}")`:'none'})}
(async()=>{
const b=await puppeteer.launch({executablePath:'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',headless:true});
const names=fs.readdirSync(root+'/Mockups').filter(f=>f.endsWith('desktop.png')).map(f=>f.replace('.png',''));
for(const n of names){
 const [,dir,page]=n.split('__');const file=`${root}/FrontEnd/html/${dir}/${page}.html`;if(!fs.existsSync(file))continue;
 const p=await b.newPage();await p.setViewport({width:1280,height:800});
 await p.goto(pathToFileURL(file).href,{waitUntil:'load'}).catch(()=>{});await new Promise(r=>setTimeout(r,500));
 let html=await p.evaluate(()=>{document.querySelectorAll('script,video,noscript,[hidden],dialog:not([open])').forEach(e=>e.remove());return '<!doctype html>'+document.documentElement.outerHTML});
 await p.close();const fd=path.dirname(file);
 html=html.replace(/<link[^>]*rel=["']stylesheet["'][^>]*>/g,m=>{const h=(m.match(/href=["']([^"']+)["']/)||[])[1];if(!h||/^https?:/.test(h))return '';const f=path.resolve(fd,h);return fs.existsSync(f)?`<style>${inlineCss(fs.readFileSync(f,'utf8'),path.dirname(f))}</style>`:''});
 html=html.replace(/<link[^>]*>/g,'');
 html=html.replace(/<style>([\s\S]*?)<\/style>/g,(m,c)=>m.includes('data:')?m:`<style>${inlineCss(c,fd)}</style>`);
 html=html.replace(/(src|poster)=["'](?!data:|https?:)([^"']+)["']/g,(m,a,u)=>{const d=dataUri(path.resolve(fd,u.split('?')[0]));return d?`${a}="${d}"`:'src=""'});
 html=html.replace(/style="([^"]*)url\(([^)]+)\)/g,(m)=>m);
 fs.writeFileSync(`${out}/${n}.html`,html);
}
await b.close()})();
