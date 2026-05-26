#!/usr/bin/env node
// Extract index/title/creator from meta.ts → JSON list

const fs = require('fs');
const inputPath = process.argv[2];
const outputPath = process.argv[3];
if (!inputPath || !outputPath) {
  console.error('Usage: node extract-titles.js <meta.ts> <out.json>');
  process.exit(1);
}

const src = fs.readFileSync(inputPath, 'utf8');
const jsLiteral = src
  .replace(/^\s*export\s+const\s+meta\s*=\s*/, '')
  .replace(/;\s*$/, '')
  .trim();
const data = (0, eval)('(' + jsLiteral + ')');

const out = data.map((a, i) => ({
  index: i,
  title: a.title,
  creator: a.creator,
}));

fs.writeFileSync(outputPath, JSON.stringify(out, null, 2), 'utf8');
console.log(`Wrote ${out.length} entries to ${outputPath}`);
