import assert from 'node:assert/strict';
import { execFile } from 'node:child_process';
import { mkdirSync, mkdtempSync, renameSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { after, describe, it } from 'node:test';
import { fileURLToPath } from 'node:url';
import { promisify } from 'node:util';

const run = promisify(execFile);
const tool = join(dirname(fileURLToPath(import.meta.url)), '..', 'code.mjs');
const made = [];

/** The code's fingerprint, asked for from a folder, of the commit checked out or of the one named. */
const fingerprint = async (cwd, ...commit) => (await run(process.execPath, [tool, ...commit], { cwd })).stdout.trim();

/** A repository of a test's own, as the tests run at the same time. */
async function repository() {
  const root = mkdtempSync(join(tmpdir(), 'trovolve-code-'));
  made.push(root);
  const git = (...args) => run('git', ['-c', 'user.name=Test', '-c', 'user.email=test@example.com', '-c', 'core.autocrlf=false', ...args], { cwd: root });
  await git('init', '--quiet');
  /** Commits the folder as it stands, with these files written first, and says what the code's fingerprint is then. */
  const commit = async (files = {}) => {
    for (const [path, text] of Object.entries(files)) {
      mkdirSync(dirname(join(root, path)), { recursive: true });
      writeFileSync(join(root, path), text);
    }
    await git('add', '--all');
    await git('commit', '--quiet', '--message', 'A change');
    return fingerprint(root);
  };
  return { root, commit };
}

describe('the fingerprint of the code', { concurrency: 6 }, () => {
  after(() => made.forEach((folder) => rmSync(folder, { recursive: true, force: true })));

  it('stays the same while only notes change, come or go', async () => {
    const { root, commit } = await repository();
    const before = await commit({ 'STEPS.md': 'one', 'Trovolve.Api/Program.cs': 'code' });
    assert.match(before, /^[0-9a-f]{64}$/);
    const notes = ['STEPS.md', 'CLAUDE.md', 'README.md', 'GLOSSARY.md', 'docs/adr/0001.md', '.claude/skills/a/SKILL.md'];
    assert.equal(await commit(Object.fromEntries(notes.map((note) => [note, 'two']))), before);
    rmSync(join(root, 'STEPS.md'));
    assert.equal(await commit(), before);
  });

  // In two halves only to run them at the same time.
  for (const others of [
    ['product.json', 'version.json', 'site/pages/support.md', 'release-notes/server.md'],
    ['Trovolve.Api/Program.cs', '.github/workflows/ci.yml', 'Trovolve.Tests/STEPS.md', 'docs.json', 'é.cs'],
  ]) {
    it(`changes with each of ${others.join(', ')}`, async () => {
      const { commit } = await repository();
      let before = await commit({ 'STEPS.md': 'one' });
      for (const path of others) {
        const now = await commit({ [path]: 'one' });
        assert.notEqual(now, before, path);
        before = now;
      }
      assert.notEqual(await commit({ [others[0]]: 'two' }), before);
    });
  }

  it('changes when a file is only renamed, or a note becomes code', async () => {
    const { root, commit } = await repository();
    const before = await commit({ 'a.cs': 'code', 'docs/b.cs': 'code' });
    renameSync(join(root, 'a.cs'), join(root, 'c.cs'));
    const renamed = await commit();
    assert.notEqual(renamed, before);
    renameSync(join(root, 'docs/b.cs'), join(root, 'b.cs'));
    assert.notEqual(await commit(), renamed);
  });

  it('is of the whole repository, whichever folder it is asked from', async () => {
    const { root, commit } = await repository();
    const whole = await commit({ 'a.cs': 'code', 'tools/b.mjs': 'code' });
    assert.equal(await fingerprint(join(root, 'tools')), whole);
  });

  it('is of another commit when one is named', async () => {
    const { root, commit } = await repository();
    const before = await commit({ 'a.cs': 'one' });
    assert.notEqual(await commit({ 'a.cs': 'two' }), before);
    assert.equal(await fingerprint(root, 'HEAD~1'), before);
  });

  it('is none, with an error, where there is no commit to read', async () => {
    const { root } = await repository();
    await assert.rejects(fingerprint(root));
  });
});
