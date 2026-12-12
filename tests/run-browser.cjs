const { spawnSync } = require('node:child_process');
const { mkdirSync } = require('node:fs');
const { resolve } = require('node:path');

const output = resolve(__dirname, '../artifacts/browser');
mkdirSync(output, { recursive: true });
for (const suite of ['studio', 'rich', 'learning', 'night']) {
  const file = resolve(__dirname, suite, 'browser.cjs');
  console.log('Running ' + suite);
  const run = spawnSync(process.execPath, [file], { cwd: output, stdio: 'inherit', timeout: 120000 });
  if (run.error) console.error(run.error.message);
  if (run.status !== 0) process.exit(run.status || 1);
}
