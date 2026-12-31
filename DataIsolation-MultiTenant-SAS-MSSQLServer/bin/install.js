#!/usr/bin/env node
// Installs the data-isolation-multitenant-sas-mssql-server skill (SKILL.md) into an
// agent skills directory. No dependencies.
//
// Usage:
//   npx data-isolation-multitenant-sas-mssql-server [--global] [--target <dir>] [--help]
//
//   Default: ./ .claude/skills/data-isolation-multitenant-sas-mssql-server/SKILL.md
//   --global: ~/.claude/skills/data-isolation-multitenant-sas-mssql-server/SKILL.md
//   --target <dir>: <dir>/data-isolation-multitenant-sas-mssql-server/SKILL.md
//                   (a trailing /SKILL.md or /data-isolation-multitenant-sas-mssql-server
//                   is honoured and not duplicated)

const fs = require('node:fs');
const path = require('node:path');
const os = require('node:os');

const SKILL_NAME = 'data-isolation-multitenant-sas-mssql-server';
const source = path.join(__dirname, '..', 'SKILL.md');

function help() {
  console.log(`data-isolation-multitenant-sas-mssql-server installer

Usage:
  npx data-isolation-multitenant-sas-mssql-server [--global] [--target <dir>] [--help]

Options:
  --global, -g     Install to ~/.claude/skills/${SKILL_NAME}/SKILL.md
  --target <dir>   Install into <dir> (e.g. .agents/skills or .codex/skills)
  --force, -f      Overwrite an existing SKILL.md that differs
                   (the diff is shown first; without --force,
                   a differing existing file aborts the install)
  --help, -h       Show this help
  --version, -v    Show the package version

Default (no flags): installs to
  ./.claude/skills/${SKILL_NAME}/SKILL.md

Then restart your agent / start a new session so the skill is picked up.`);
}

function version() {
  try {
    const pkg = JSON.parse(fs.readFileSync(path.join(__dirname, '..', 'package.json'), 'utf8'));
    console.log(pkg.version);
  } catch {
    console.log('1.0.0');
  }
}

function parseArgs(argv) {
  const args = { global: false, target: null, force: false };
  for (let i = 0; i < argv.length; i++) {
    const a = argv[i];
    if (a === '--help' || a === '-h') { help(); process.exit(0); }
    if (a === '--version' || a === '-v') { version(); process.exit(0); }
    if (a === '--global' || a === '-g') { args.global = true; }
    else if (a === '--force' || a === '-f') { args.force = true; }
    else if (a === '--target') {
      if (!argv[++i]) { console.error('Error: --target requires a directory'); process.exit(1); }
      args.target = argv[i];
    } else if (a.startsWith('--target=')) {
      args.target = a.slice('--target='.length);
    } else {
      console.error(`Error: unknown argument: ${a}`);
      help();
      process.exit(1);
    }
  }
  return args;
}

function resolveDestination(args) {
  if (args.target) {
    let dir = path.resolve(args.target);
    // Honour explicit file or skill-dir targets without duplicating.
    if (path.basename(dir) === 'SKILL.md') return dir;
    if (path.basename(dir) === SKILL_NAME) return path.join(dir, 'SKILL.md');
    return path.join(dir, SKILL_NAME, 'SKILL.md');
  }
  const base = args.global ? path.join(os.homedir(), '.claude', 'skills') : path.join(process.cwd(), '.claude', 'skills');
  return path.join(base, SKILL_NAME, 'SKILL.md');
}

// Unified line diff (--- existing, +++ new) via LCS. Used before
// overwriting so local edits are never lost silently.
function diffLines(oldText, newText) {
  const oldLines = oldText.split('\n');
  const newLines = newText.split('\n');
  const n = oldLines.length, m = newLines.length;
  const dp = Array.from({ length: n + 1 }, () => new Array(m + 1).fill(0));
  for (let i = 0; i < n; i++) {
    for (let j = 0; j < m; j++) {
      dp[i + 1][j + 1] = oldLines[i] === newLines[j]
        ? dp[i][j] + 1
        : Math.max(dp[i + 1][j], dp[i][j + 1]);
    }
  }
  const ops = [];
  let i = n, j = m;
  while (i > 0 && j > 0) {
    if (oldLines[i - 1] === newLines[j - 1]) { ops.push({ type: ' ', text: oldLines[i - 1] }); i--; j--; }
    else if (dp[i - 1][j] >= dp[i][j - 1]) { ops.push({ type: '-', text: oldLines[i - 1] }); i--; }
    else { ops.push({ type: '+', text: newLines[j - 1] }); j--; }
  }
  while (i > 0) { ops.push({ type: '-', text: oldLines[i - 1] }); i--; }
  while (j > 0) { ops.push({ type: '+', text: newLines[j - 1] }); j--; }
  ops.reverse();
  // Emit hunks with up to 3 lines of context around each change.
  const out = ['--- existing SKILL.md', '+++ new SKILL.md'];
  let idx = 0;
  while (idx < ops.length) {
    const changeAt = ops.findIndex((op, k) => k >= idx && op.type !== ' ');
    if (changeAt === -1) break;
    const start = Math.max(idx, changeAt - 3);
    for (let k = start; k < changeAt; k++) out.push(` ${ops[k].text}`);
    let k = changeAt;
    while (k < ops.length && ops[k].type !== ' ') { out.push(`${ops[k].type}${ops[k].text}`); k++; }
    for (let t = 0; t < 3 && k < ops.length; t++, k++) out.push(` ${ops[k].text}`);
    idx = k;
  }
  return out.join('\n');
}

function main() {
  if (!fs.existsSync(source)) {
    console.error(`Error: SKILL.md not found at ${source}`);
    process.exit(1);
  }
  const args = parseArgs(process.argv.slice(2));
  const dest = resolveDestination(args);
  const newText = fs.readFileSync(source, 'utf8');
  if (fs.existsSync(dest)) {
    const existing = fs.readFileSync(dest, 'utf8');
    if (existing === newText) {
      console.log(`${dest} is already up to date.`);
      return;
    }
    console.log(`Existing ${dest} differs from the packaged SKILL.md:`);
    console.log(diffLines(existing, newText));
    if (!args.force) {
      console.error('Refusing to overwrite without --force (local edits preserved).');
      process.exit(1);
    }
  }
  fs.mkdirSync(path.dirname(dest), { recursive: true });
  fs.writeFileSync(dest, newText);
  console.log(`Installed ${SKILL_NAME} skill to ${dest}`);
  console.log('Restart your agent / start a new session to pick up the skill.');
}

main();
