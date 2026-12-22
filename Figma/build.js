const fs=require('fs');
fs.writeFileSync('plugin/code.js',fs.readFileSync('plugin/code.template.js','utf8').replace('__LINKS__',fs.readFileSync('links.json','utf8')));
