// node tools/code.mjs [commit]: a fingerprint of everything committed but the notes, the same for two commits when only notes differ.
// GitHub's checks name by it the code their Mac jobs have passed on, and do not run them again on the same code (ci.yml, iphone.yml).
import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';

// Files no program carries and no test reads; a folder ends in a slash. When in doubt a file is left out of this list, which
// only costs a run. Never here: site/pages, release-notes, product.json and version.json, which the programs carry.
const NOTES = ['STEPS.md', 'CLAUDE.md', 'README.md', 'GLOSSARY.md', 'docs/', '.claude/'];

const isNote = (path) => NOTES.some((note) => (note.endsWith('/') ? path.startsWith(note) : path === note));

const commit = process.argv[2] ?? 'HEAD';
// Each entry is "mode type hash<tab>path", ended by a NUL so that no name is quoted.
const files = execFileSync('git', ['ls-tree', '-r', '-z', '--full-tree', commit], { encoding: 'utf8', maxBuffer: 64 * 1024 * 1024 }).split('\0');
const code = files.filter((file) => !isNote(file.slice(file.indexOf('\t') + 1)));

console.log(createHash('sha256').update(code.join('\0')).digest('hex'));
