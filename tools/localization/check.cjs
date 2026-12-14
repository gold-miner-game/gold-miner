#!/usr/bin/env node
// Dependency-free text QA: node tools/localization/check.cjs
const fs = require('fs');
const path = require('path');
const root = path.resolve(__dirname, '../../Assets/Resources/Localization');
const languages = ['eng','schinese','tchinese','japanese','koreana','french','german','spanish','latam','brazilian','russian','italian','polish','turkish','ukrainian'];
const files = dir => fs.readdirSync(dir,{withFileTypes:true}).flatMap(e => e.isDirectory() ? files(path.join(dir,e.name)) : [path.join(dir,e.name)]);
const errors = [], warnings = [], summary = [];
const names = ['Oinky Oinky','Mr. Hyde','MR. HYDE','JK. Rolling','JK. ROLLING','Elsa','Hulk','Scrat','Rero Rero','Evil Meowmeow'];
const read = p => fs.readFileSync(p,'utf8').replace(/^\uFEFF/,'');
const parse = p => {
  const raw=read(p), keys=[...raw.matchAll(/^\s*"((?:[^"\\]|\\.)*)"\s*:/gm)].map(m=>JSON.parse('"'+m[1]+'"'));
  if(new Set(keys).size!==keys.length) errors.push(`${p}: duplicate keys`);
  const table=JSON.parse(raw);
  for(const [k,v] of Object.entries(table)) if(typeof v!=='string'||!v.trim()) errors.push(`${p}: ${k} empty/non-string`);
  return table;
};
const tokens = text => (text.match(/\{\d+[^}]*\}|<[^>]+>|\[(?:[A-Z0-9]|Enter|Esc|Space|Tab)\]/g)||[]).sort().join('|');
const storyStructure = text => text.split(/\r?\n/).flatMap(line => {
  if(line.startsWith('#choice ')) return ['#choice '+line.slice(8).split('|').map(x=>x.split(':')[0]).join('|')];
  if(line.startsWith('#if ')||line==='#endif') return [line];
  const who=line.match(/^\d+\./), events=line.match(/\s#(?:point_goods|storm_off)\b/g)||[];
  return [...(who?[who[0]]:[]),...events];
}).join('\n');
const original=files(path.join(root,'eng')).filter(p=>/\.(json|txt)$/.test(p));
const known=new Set();
for(const p of original.filter(p=>p.endsWith('.json'))) for(const key of Object.keys(parse(p))) known.add(key);
for(const lang of languages) {
  let keys=0, stories=0, unchanged=0;
  for(const src of original) {
    const rel=path.relative(path.join(root,'eng'),src), dest=path.join(root,lang,rel);
    if(!fs.existsSync(dest)){errors.push(`${lang}/${rel}: missing file`);continue;}
    if(src.endsWith('.txt')) {
      stories++;
      if(storyStructure(read(src))!==storyStructure(read(dest))) errors.push(`${lang}/${rel}: altered speaker/command/choice structure`);
      continue;
    }
    let source, table;
    try {source=parse(src);table=parse(dest);} catch(e){errors.push(`${lang}/${rel}: ${e.message}`);continue;}
    for(const [k,v] of Object.entries(source)) {
      keys++;
      if(!(k in table)){errors.push(`${lang}/${rel}: missing ${k}`);continue;}
      if(tokens(v)!==tokens(table[k]))errors.push(`${lang}/${rel}: altered format/tag/hotkey ${k}`);
      for(const name of names) if(v.includes(name)&&!table[k].includes(name)) errors.push(`${lang}/${rel}: altered character/game name ${k}: ${name}`);
      if(/__[0-9]+__/.test(table[k]))errors.push(`${lang}/${rel}: unrestored translation token ${k}`);
      if(table[k].includes('\uFFFD'))errors.push(`${lang}/${rel}: Unicode replacement character ${k}`);
      if(lang!=='eng'&&table[k]===v&&/[a-z]{3,}/i.test(v.replace(/<[^>]+>|\{[^}]+\}/g,'')))unchanged++;
      // Long translations are review candidates, not automatically bugs.
      if(lang!=='eng'&&table[k].length>Math.max(50,v.length*1.8))warnings.push(`${lang}: long text ${k}`);
    }
    for(const k of Object.keys(table))if(!(k in source))errors.push(`${lang}/${rel}: stale extra key ${k}`);
  }
  summary.push({language:lang,keys,stories,unchanged});
}
// Literal keys in runtime scripts and in JSON data must resolve in English.
// Level introductions are loaded from data, not from literal Loc.T calls. Requiring keys here
// catches an untranslated guide even when all locale tables have perfectly matching key sets.
for(const p of files(path.resolve(__dirname,'../../Assets/Resources/Levels')).filter(p=>p.endsWith('.json'))) {
  for(const m of read(p).matchAll(/"guide"\s*:\s*("(?:[^"\\]|\\.)*")/g)) {
    const guide=JSON.parse(m[1].replace(/\r/g,'\\r').replace(/\n/g,'\\n'));
    if(guide.trim()&&!known.has(guide)) errors.push(`${path.basename(p)}: guide must reference a localization key: ${guide.slice(0,80)}`);
  }
}
const scripts=files(path.resolve(__dirname,'../../Assets/Scripts')).filter(p=>p.endsWith('.cs'));
for(const p of scripts) {
  const code=read(p).replace(/\/\/[^\n]*/g,'');
  for(const m of code.matchAll(/Loc\.(?:T|F|Resolve)\(\s*"([^"]+)"\s*(?:,|\))/g))if(!known.has(m[1]))errors.push(`${path.basename(p)}: unknown key ${m[1]}`);
}
const out=path.resolve(__dirname,'../../artifacts/localization');fs.mkdirSync(out,{recursive:true});
fs.writeFileSync(path.join(out,'text-quality-report.json'),JSON.stringify({summary,errors,warnings},null,2)+'\n');
console.table(summary);
console.log(`${errors.length} errors, ${warnings.length} length review candidates`);
for(const error of errors.slice(0,40))console.error(error);
process.exitCode=errors.length?1:0;
