import test from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const __filename = fileURLToPath(import.meta.url);
const __dirname = path.dirname(__filename);
const repoRoot = path.resolve(__dirname, '..');
const wwwroot = path.join(repoRoot, 'KhoBackend', 'wwwroot');

function walkFiles(dir, extFilter, excludeNames = new Set()) {
  const results = [];
  for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
    const full = path.join(dir, entry.name);
    if (entry.isDirectory()) {
      results.push(...walkFiles(full, extFilter, excludeNames));
    } else if (entry.isFile() && extFilter(entry.name) && !excludeNames.has(entry.name)) {
      results.push(full);
    }
  }
  return results;
}

test('index.html shell is compact (< 12 KB) and all data-view HTML partials exist', () => {
  const indexPath = path.join(wwwroot, 'index.html');
  const indexStat = fs.statSync(indexPath);
  assert.ok(indexStat.size < 12 * 1024, `index.html (${indexStat.size} bytes) must be < 12 KB`);

  const indexHtml = fs.readFileSync(indexPath, 'utf8');
  const placeholderMatches = [...indexHtml.matchAll(/<div[^>]+data-view="([^"]+\.html)"[^>]*>/g)];
  assert.ok(placeholderMatches.length >= 10, `Expected >= 10 partial placeholders, got ${placeholderMatches.length}`);

  for (const m of placeholderMatches) {
    const relPath = m[1];
    const targetPath = path.join(wwwroot, relPath);
    assert.ok(fs.existsSync(targetPath), `Missing view partial referenced by data-view: ${relPath}`);
  }
});

test('Combined index.html + views/*.html have zero duplicate IDs and every static getElementById resolves', () => {
  const indexHtml = fs.readFileSync(path.join(wwwroot, 'index.html'), 'utf8');
  const viewFiles = walkFiles(path.join(wwwroot, 'views'), name => name.endsWith('.html'));
  const htmlSources = [{ file: 'index.html', content: indexHtml }];
  for (const vf of viewFiles) {
    htmlSources.push({
      file: path.relative(wwwroot, vf).replace(/\\/g, '/'),
      content: fs.readFileSync(vf, 'utf8')
    });
  }

  const staticHtmlIds = new Map();
  const duplicateIds = [];
  for (const src of htmlSources) {
    for (const match of src.content.matchAll(/\bid="([^"${}]+)"/g)) {
      const id = match[1];
      if (staticHtmlIds.has(id)) {
        duplicateIds.push(`${id} (in ${staticHtmlIds.get(id)} and ${src.file})`);
      } else {
        staticHtmlIds.set(id, src.file);
      }
    }
  }

  assert.deepEqual(duplicateIds, [], `Duplicate static HTML IDs detected: ${duplicateIds.join(', ')}`);

  // Collect IDs also injected dynamically by JS templates (such as modal detail elements & view_loader overlay)
  const jsFiles = [
    path.join(wwwroot, 'app.js'),
    ...walkFiles(path.join(wwwroot, 'js'), name => name.endsWith('.js'), new Set(['chart.min.js']))
  ];

  const dynamicJsIds = new Set();
  for (const jf of jsFiles) {
    const code = fs.readFileSync(jf, 'utf8');
    for (const match of code.matchAll(/\bid=["']([a-zA-Z0-9_-]+)["']/g)) {
      dynamicJsIds.add(match[1]);
    }
    for (const match of code.matchAll(/\.id\s*=\s*["']([a-zA-Z0-9_-]+)["']/g)) {
      dynamicJsIds.add(match[1]);
    }
  }

  const missingIds = [];
  for (const jf of jsFiles) {
    const relJs = path.relative(wwwroot, jf).replace(/\\/g, '/');
    const code = fs.readFileSync(jf, 'utf8');
    for (const match of code.matchAll(/getElementById\(\s*['"]([a-zA-Z0-9_-]+)['"]\s*\)/g)) {
      const targetId = match[1];
      if (!staticHtmlIds.has(targetId) && !dynamicJsIds.has(targetId)) {
        missingIds.push(`${targetId} referenced in ${relJs}`);
      }
    }
  }

  assert.deepEqual(missingIds, [], `Missing DOM element IDs: ${missingIds.join(', ')}`);
});
