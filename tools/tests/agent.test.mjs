import assert from 'node:assert/strict';
import { describe, it } from 'node:test';
import { ANSWER, WINDOWS_HEADING, branchName, ending, forPublic, forWindows, isAnswered, judge, lastSaid, looksSecret, notice, readSession, report, roleOf, startable } from '../agent/rules.mjs';
import { Halt, TRIES, WAITS, createAnswers, createRunner } from '../agent/runner.mjs';
import { readConfig } from '../agent/system.mjs';

const config = readConfig();
const answer = (more = {}) => ({ status: 'done', question: '', summary: 'It works.', decisions: [], confirm: [], checked: [], notChecked: [], neonChanges: [], windowsWork: [], waitingOnJamie: [], followUps: [], ...more });
const ticket = (number, more = {}) => ({ number, state: 'open', author: config.owner, labels: ['ready-for-agent'], blockers: [], ...more });
const passed = config.workflows.map((workflowName, i) => ({ databaseId: i + 1, workflowName, status: 'completed', conclusion: 'success', event: 'pull_request' }));
const good = [{ name: 'CodeQL', bucket: 'pass' }, { name: 'testflight', bucket: 'skipping' }];

describe('the part a computer plays', () => {
  it('is the lead on a Mac, only handed-over work on Windows, and none elsewhere', () => {
    assert.equal(roleOf('darwin'), 'lead');
    assert.equal(roleOf('win32'), 'windows');
    assert.throws(() => roleOf('linux'), /not on linux/);
  });
});

describe('which tickets are taken', () => {
  it('starts those of the owner that are marked ready and held up by nothing', () => {
    const merged = ticket(1, { labels: ['ready-for-agent', 'agent: merged'] });
    const all = [
      merged,
      ticket(2, { state: 'closed' }),
      ticket(3, { blockers: [merged, ticket(2, { state: 'closed' })] }),
      ticket(4, { blockers: [ticket(3)] }),
      ticket(5, { author: 'stranger' }),
      ticket(6, { labels: [] }),
      ticket(7, { labels: ['ready-for-agent', 'agent: stuck'] }),
    ];
    assert.deepEqual(startable(all, config.owner).map((t) => t.number), [3]);
  });

  it("starts those with work only Jamie can do, but none that waits for an answer, and a merged one only on Jamie's word", () => {
    const merged = ['waits: jamie', 'agent: merged'];
    const all = [
      ticket(1, { labels: ['waits: jamie'] }),
      ticket(2, { labels: ['waits: jamie', 'agent: asking'] }),
      ticket(3, { labels: merged }),
      ticket(4, { labels: merged, reply: 'It works on my iPhone.' }),
      ticket(5, { labels: [...merged, 'needs: windows'], reply: 'Yes' }),
      ticket(6, { labels: merged, reply: 'Yes', state: 'closed' }),
      ticket(7, { labels: merged, reply: 'Yes', author: 'stranger' }),
    ];
    assert.deepEqual(startable(all, config.owner).map((t) => t.number), [1, 4]);
  });

  it('gives Windows only what a Mac has flagged', () => {
    const flagged = { labels: ['needs: windows'] };
    const all = [ticket(1), ticket(2, flagged), ticket(3, { ...flagged, state: 'closed' }), ticket(4, { ...flagged, author: 'stranger' }), ticket(5, { labels: ['needs: windows', 'agent: stuck'] })];
    assert.deepEqual(forWindows(all, config.owner).map((t) => t.number), [2]);
  });

  it('names a branch after its ticket', () => {
    assert.equal(branchName(182, 'iPhone: pictures read whole and measured as on a computer', 'lead'), 'agent/182-iphone-pictures-read-whole-and-measured');
    assert.equal(branchName(182, 'iPhone: pictures', 'windows'), 'agent/182-windows-iphone-pictures');
  });
});

describe('what became of a session', () => {
  const said = (value, code = 1) => readSession({ code, stdout: JSON.stringify(value), stderr: '' }).kind;
  it('is told from what Claude left', () => {
    assert.deepEqual(readSession({ code: 0, stdout: JSON.stringify({ structured_output: { a: 1 } }), stderr: '' }), { kind: 'answer', answer: { a: 1 } });
    assert.equal(said({ is_error: true, result: "You've hit your session limit · resets 3:45pm" }), 'limit');
    assert.equal(said({ is_error: true, api_error_status: 429 }), 'limit');
    assert.equal(said({ is_error: true, result: 'Login expired' }), 'signedOut');
    assert.equal(said({ is_error: true, api_error_status: 401, result: 'no' }), 'signedOut');
    assert.equal(said({ subtype: 'error_during_execution' }, 0), 'error');
    assert.equal(readSession({ code: 1, stdout: '', stderr: 'No conversation found with session ID: x' }).kind, 'unknown');
  });
});

describe("how GitHub's checks stand", () => {
  const but = (i, more) => passed.map((r, n) => (n === i ? { ...r, ...more } : r));
  it('passes only when every wanted workflow ran on the pull request and nothing failed', () => {
    assert.equal(judge(passed, good, config.workflows).state, 'passed');
    assert.equal(judge(passed.slice(1), good, config.workflows).state, 'waiting');
    assert.equal(judge(but(0, { event: 'push' }), good, config.workflows).state, 'waiting');
    assert.equal(judge(but(0, { status: 'in_progress', conclusion: null }), good, config.workflows).state, 'waiting');
    assert.equal(judge(passed, [...good, { name: 'x', bucket: 'pending' }], config.workflows).state, 'waiting');
    assert.equal(judge(passed, [], config.workflows).state, 'waiting');
    assert.equal(judge(but(1, { conclusion: 'cancelled' }), good, config.workflows).state, 'cancelled');
    assert.deepEqual(judge(but(1, { conclusion: 'failure' }), good, config.workflows).runs.map((r) => r.databaseId), [2]);
    assert.deepEqual(judge(passed, [{ name: 'CodeQL', bucket: 'fail' }, { name: 'y', bucket: 'cancel' }], config.workflows), { state: 'failed', runs: [{ workflowName: 'CodeQL' }, { workflowName: 'y' }] });
  });

  it('goes by the last run of a workflow, whatever order they come in', () => {
    assert.equal(judge([{ ...passed[0], databaseId: 99 }, { ...passed[0], conclusion: 'failure' }, ...passed.slice(1)], good, config.workflows).state, 'passed');
  });
});

describe('what is written on a ticket', () => {
  it('names no folder or address of a person, and notifies nobody', () => {
    assert.equal(forPublic('C:\\Users\\sam\\x, C:/Users/sam/z, /c/Users/sam/y, sam@example.com, @neon', 'C:\\Users\\sam'), '~\\x, ~/z, ~/y, [email], @\u200bneon');
    assert.equal(forPublic('/Users/sam/x', '/Users/sam'), '~/x');
  });

  it('says what was done, and hands Windows its part', () => {
    const full = report({ answer: answer({ decisions: ['A'], windowsWork: ['Run B'] }), pr: 5, role: 'lead', mark: 'm' });
    assert.match(full, /^<!-- m -->\n\*\*Worked by the ticket agent on the Mac\.\*\* Merged by pull request #5\./);
    assert.match(full, /## Decisions made\n- A/);
    assert.ok(full.endsWith(`${WINDOWS_HEADING}\n- Run B`));
    assert.match(report({ answer: answer(), role: 'windows', mark: 'm' }), /on Windows\.\*\* Nothing in the code changed/);
  });

  it('closes a ticket only when nothing of it is left', () => {
    assert.deepEqual(ending({ answer: answer(), role: 'lead', labels: [] }), { add: [], remove: [], close: true });
    assert.deepEqual(ending({ answer: answer({ confirm: ['?'] }), role: 'windows', labels: ['needs: windows'] }), { add: ['needs: jamie'], remove: ['needs: windows'], close: true });
    assert.deepEqual(ending({ answer: answer({ windowsWork: ['B'] }), role: 'lead', labels: [] }), { add: ['needs: windows', 'agent: merged'], remove: [], close: false });
    assert.deepEqual(ending({ answer: answer({ waitingOnJamie: ['C'] }), role: 'lead', labels: [] }), { add: ['waits: jamie', 'agent: merged'], remove: [], close: false });
    assert.equal(ending({ answer: answer(), role: 'windows', labels: ['waits: jamie'] }).close, false);
    assert.deepEqual(ending({ answer: answer(), role: 'lead', labels: ['waits: jamie'] }), { add: [], remove: ['waits: jamie'], close: true });
    assert.deepEqual(ending({ answer: answer({ waitingOnJamie: ['C'] }), role: 'lead', labels: ['waits: jamie'] }).remove, []);
  });

  it('asks a session for every part of its answer', () => assert.deepEqual(Object.keys(ANSWER.properties).sort(), [...ANSWER.required].sort()));
});

/** A GitHub, a git and a Claude that answer from memory, keeping what was asked of them. */
function world({ tickets = [], sessions = [], beside = { ticket: 0, why: 'unsure' }, on = [], files = {}, stopAfter = Infinity } = {}) {
  const issues = tickets.map((t) => ({ number: t.number, state: 'open', title: `Ticket ${t.number}`, user: { login: config.owner }, labels: ['ready-for-agent'], comments: [], blockers: [], ...t }));
  const issue = (n) => issues.find((i) => i.number === Number(n));
  const shape = (i) => ({ ...i, labels: i.labels.map((name) => ({ name })) });
  const w = { issues, asked: [], sleeps: [], logs: [], prompts: [], notices: [], copied: [], files: { ...files }, prs: [], merged: [], behind: [], stop: false };
  const ok = (value = '') => ({ code: 0, stdout: typeof value === 'string' ? value : JSON.stringify(value), stderr: '' });
  let ids = 0;
  function reply(command, args, { input } = {}) {
    const line = `${command} ${args.join(' ')}`;
    for (const rule of on) {
      if (rule.times !== 0 && rule.match.test(line)) {
        if (rule.times) rule.times -= 1;
        return typeof rule.reply === 'function' ? rule.reply(w) : rule.reply;
      }
    }
    if (command === 'claude' && args[0] === '-p') {
      if (args.includes('dontAsk')) return ok({ structured_output: beside });
      w.prompts.push(input);
      const next = sessions.shift() ?? answer();
      return next.code === undefined ? ok({ structured_output: next }) : next;
    }
    if (command === 'claude') return ok('mattpocock-skills@claude-plugins-official');
    if (/sub_issues/.test(line)) return ok(issues.map(shape));
    if (/^gh issue list/.test(line)) return ok(issues.filter((i) => i.state === 'open' && i.labels.includes(args[args.indexOf('--label') + 1])).map((i) => ({ ...shape(i), author: i.user })));
    if (/^gh api user/.test(line)) return ok(`${config.owner}\n`);
    if (/blocked_by/.test(line)) return ok(issue(line.match(/issues\/(\d+)\/dep/)[1]).blockers.map((n) => shape(issue(n))));
    if (/^gh repo view/.test(line)) return ok({ viewerPermission: 'ADMIN' });
    if (/^gh issue view/.test(line)) return ok(shape(issue(args[2])));
    if (/^gh issue comment/.test(line)) issue(args[2]).comments.push({ author: { login: config.owner }, body: args.at(-1) });
    if (/^gh issue close/.test(line)) issue(args[2]).state = 'closed';
    if (/^gh issue edit/.test(line)) {
      args.forEach((a, i) => {
        if (a === '--add-label') issue(args[2]).labels.push(args[i + 1]);
        if (a === '--remove-label') issue(args[2]).labels = issue(args[2]).labels.filter((l) => l !== args[i + 1]);
      });
    }
    if (/^gh pr create/.test(line)) w.prs.push({ number: 500 + w.prs.length, head: args[args.indexOf('--head') + 1], state: 'OPEN' });
    if (/^gh pr list/.test(line)) return ok(w.prs.filter((p) => p.head === args[args.indexOf('--head') + 1]));
    if (/^gh pr view/.test(line)) return ok(w.prs.find((p) => p.number === Number(args[2])));
    if (/^gh pr merge/.test(line)) {
      w.prs.find((p) => p.number === Number(args[2])).state = 'MERGED';
      w.merged.push(Number(args[2]));
    }
    if (/ls-remote/.test(line)) return ok('abc\trefs/heads/x');
    if (/^gh run list/.test(line)) return ok(passed);
    if (/^gh pr checks/.test(line)) return ok(good);
    if (/rev-parse --verify --quiet refs\/heads/.test(line) || /rev-parse --verify --quiet refs\/remotes\/origin\/agent/.test(line)) return { code: 1, stdout: '', stderr: '' };
    if (/rev-list --count origin\/main/.test(line)) return ok('2\n');
    if (/rev-list --count HEAD\.\./.test(line)) return ok(w.behind.shift() ?? '0');
    if (/rev-parse HEAD/.test(line)) return ok('abc');
    return ok();
  }
  w.io = {
    pid: 7,
    home: '/Users/sam',
    root: '/repo',
    id: () => `id${(ids += 1)}`,
    folder: (name) => `/work/${name}`,
    instructions: () => '/instructions.md',
    alive: (pid) => pid === 99,
    read: (name) => (w.files[name] ? structuredClone(w.files[name]) : undefined),
    write: (name, value) => void (w.files[name] = structuredClone(value)),
    stopAsked: (key, forget) => !forget && w.stop,
    log: (line) => void w.logs.push(line),
    copy: (file, to) => void w.copied.push(`${file} > ${to}`),
    async notify(text) {
      w.notices.push(text);
      return w.notifies;
    },
    async sleep(ms) {
      w.sleeps.push(ms);
      if (w.sleeps.length >= stopAfter) w.stop = true;
    },
    async run(command, args, options) {
      w.asked.push(`${command} ${args.join(' ')}`);
      return reply(command, args, options);
    },
  };
  w.runner = (role = 'lead', name = 'decoders') => createRunner({ io: w.io, config, name, role });
  w.did = (pattern) => w.asked.filter((line) => pattern.test(line)).length;
  return w;
}
const failing = (text, more = {}) => ({ code: 1, stdout: JSON.stringify({ is_error: true, result: text, ...more }), stderr: '' });
const no = { code: 1, stdout: '', stderr: 'refused' };

describe('the agent on a Mac', () => {
  it('works each ticket in a session and a branch of its own, in order, and merges and closes it before the next', async () => {
    const w = world({ tickets: [{ number: 1 }, { number: 2, blockers: [1] }] });
    await w.runner().start();
    assert.deepEqual(w.prompts, ['/mattpocock-skills:implement #1', '/mattpocock-skills:implement #2']);
    assert.deepEqual(w.merged, [500, 501]);
    assert.ok(w.issues.every((i) => i.state === 'closed' && i.comments.length === 1));
    const order = w.asked.filter((l) => /^git.*worktree add|^gh (pr merge|issue close)/.test(l)).map((l) => l.match(/worktree add|pr merge|issue close/)[0]);
    assert.deepEqual(order, ['worktree add', 'pr merge', 'issue close', 'worktree add', 'pr merge', 'issue close']);
    assert.equal(new Set(w.asked.filter((l) => l.includes('--session-id')).map((l) => l.split('--session-id ')[1])).size, 2);
    assert.match(w.asked.find((l) => l.startsWith('gh pr merge')), /--admin --match-head-commit abc/);
    assert.equal(w.logs.at(-1), 'Nothing is left that can be started.');
  });

  it('works two together when neither touches the other, and starts nothing new until both are merged', async () => {
    const w = world({ tickets: [{ number: 1 }, { number: 2 }, { number: 3, blockers: [1] }], beside: { ticket: 2, why: 'apart' } });
    await w.runner().start();
    const lines = w.asked.filter((l) => /^git.*worktree add|^gh issue close/.test(l)).map((l) => (l.startsWith('gh') ? 'close' : 'add'));
    assert.deepEqual(lines, ['add', 'add', 'close', 'close', 'add', 'close']);
  });

  it('works one when Claude cannot say whether two go together', async () => {
    const w = world({ tickets: [{ number: 1 }, { number: 2 }], on: [{ match: /dontAsk/, reply: no }] });
    await w.runner().start();
    assert.deepEqual(w.merged, [500, 501]);
  });

  it('hands Windows its part and goes on to what depends on the ticket', async () => {
    const w = world({ tickets: [{ number: 1 }, { number: 2, blockers: [1] }], sessions: [answer({ windowsWork: ['Time a scan'] })] });
    await w.runner().start();
    assert.equal(w.issues[0].state, 'open');
    assert.ok(['needs: windows', 'agent: merged'].every((l) => w.issues[0].labels.includes(l)));
    assert.equal(w.issues[1].state, 'closed');
  });

  it('opens no pull request when nothing in the code changed', async () => {
    const w = world({ tickets: [{ number: 1 }], on: [{ match: /rev-list --count origin\/main/, reply: { code: 0, stdout: '0', stderr: '' } }] });
    await w.runner().start();
    assert.equal(w.prs.length, 0);
    assert.equal(w.issues[0].state, 'closed');
  });

  it("carries on in the same session once the plan's limit has reset", async () => {
    const limit = failing("You've hit your weekly limit · resets Mon 12:00am");
    const w = world({ tickets: [{ number: 1 }], sessions: [limit, limit, answer()] });
    await w.runner().start();
    assert.deepEqual(w.sleeps, [WAITS.limit, WAITS.limit]);
    const asked = w.asked.filter((l) => /--session-id|--resume/.test(l)).map((l) => l.split(' ').slice(-2));
    assert.deepEqual(asked.map(([how]) => how), ['--session-id', '--resume', '--resume']);
    assert.equal(new Set(asked.map(([, id]) => id)).size, 1);
    assert.match(w.prompts[1], /^Carry on with ticket #1/);
  });

  it('starts the session afresh when Claude does not know it, and tries again after an error', async () => {
    const w = world({ tickets: [{ number: 1 }], sessions: [failing('overloaded'), { code: 1, stdout: '', stderr: 'No conversation found with session ID' }, answer()] });
    await w.runner().start();
    assert.equal(w.did(/--session-id/), 2);
    assert.equal(w.prompts[2], '/mattpocock-skills:implement #1');
  });

  it('stops as a whole when Claude is signed out, keeping its place', async () => {
    const w = world({ tickets: [{ number: 1 }], sessions: [failing('Not logged in · Please run /login')] });
    await assert.rejects(w.runner().start(), Halt);
    assert.equal(w.files['decoders-lead.json'].jobs[0].issue, 1);
    await w.runner().start();
    assert.equal(w.did(/worktree add/), 1);
    assert.equal(w.issues[0].state, 'closed');
  });

  it('calls a ticket stuck when its session does, and goes on with those that do not need it', async () => {
    const w = world({ tickets: [{ number: 1 }, { number: 2, blockers: [1] }, { number: 3 }], sessions: [answer({ status: 'stuck', summary: 'Needs a phone.' })], stopAfter: 1 });
    await w.runner().start();
    assert.ok(w.issues[0].labels.includes('agent: stuck'));
    assert.match(w.issues[0].comments[0].body, /waits on the branch[\s\S]*Needs a phone\./);
    assert.deepEqual(w.issues.map((i) => i.state), ['open', 'open', 'closed']);
  });

  it('gives a ticket up when its session keeps failing, saying so though nothing could be pushed', async () => {
    const w = world({ tickets: [{ number: 1 }], stopAfter: TRIES.errors, sessions: Array.from({ length: TRIES.errors }, () => failing('broken')), on: [{ match: / push /, reply: no }] });
    await w.runner().start();
    assert.match(w.issues[0].comments[0].body, /by this try\.\n\nClaude's session failed 10 times/);
  });

  it('sends a session back for what it left uncommitted, keeping what it had listed', async () => {
    const w = world({ tickets: [{ number: 1 }], sessions: [answer({ decisions: ['A'] }), answer({ decisions: ['B'] })], on: [{ match: /status --porcelain/, times: 1, reply: { code: 0, stdout: ' M x', stderr: '' } }] });
    await w.runner().start();
    assert.match(w.prompts[1], /not committed/);
    assert.match(w.issues[0].comments[0].body, /- A\n- B/);
  });

  it('never merges past a failed check: it sends the session back, and gives up in the end', async () => {
    const failed = { code: 0, stdout: JSON.stringify([{ ...passed[0], conclusion: 'failure' }]), stderr: '' };
    const once = world({ tickets: [{ number: 1 }], on: [{ match: /run list/, times: 1, reply: failed }] });
    await once.runner().start();
    assert.match(once.prompts[1], /checks failed on pull request #500:\n- Trovolve CI \(gh run view 1 --log-failed\)/);
    assert.deepEqual(once.merged, [500]);
    const always = world({ stopAfter: 1, tickets: [{ number: 1 }], on: [{ match: /pr checks/, reply: { code: 1, stdout: '[{"name":"CodeQL","bucket":"fail"}]', stderr: '' } }] });
    await always.runner().start();
    assert.deepEqual(always.merged, []);
    assert.ok(always.issues[0].labels.includes('agent: stuck'));
  });

  it('asks again for a check GitHub cancelled, and gives up when that never ends', async () => {
    const cancelled = { code: 0, stdout: JSON.stringify(passed.map((r, i) => (i ? r : { ...r, conclusion: 'cancelled' }))), stderr: '' };
    const once = world({ tickets: [{ number: 1 }], on: [{ match: /run list/, times: 1, reply: cancelled }] });
    await once.runner().start();
    assert.equal(once.did(/run rerun 1 .*--failed/), 1);
    assert.deepEqual(once.merged, [500]);
    const always = world({ stopAfter: 1, tickets: [{ number: 1 }], on: [{ match: /run list/, reply: cancelled }] });
    await always.runner().start();
    assert.match(always.issues[0].comments[0].body, /never finished/);
  });

  it('gives up on checks that never come', async () => {
    const w = world({ stopAfter: 1, tickets: [{ number: 1 }], on: [{ match: /pr checks/, reply: { code: 1, stdout: '', stderr: 'no checks' } }] });
    await w.runner().start();
    assert.equal(w.sleeps.length, TRIES.checks);
    assert.deepEqual(w.merged, []);
  });

  it('takes in what main gained, has conflicts settled, and checks again before merging', async () => {
    const w = world({ tickets: [{ number: 1 }], on: [{ match: /merge --no-edit/, times: 1, reply: no }] });
    w.behind = ['3', '1', '1', '0', '0'];
    await w.runner().start();
    assert.match(w.prompts[1], /left conflicts/);
    assert.equal(w.did(/merge --no-edit/), 2);
    assert.equal(w.did(/run list/), 2);
    assert.deepEqual(w.merged, [500]);
  });

  it('does nothing twice when it was cut short after a merge', async () => {
    const job = { id: 'j', issue: 1, title: 'Ticket 1', phase: 'merge', fixes: 0, answer: answer(), branch: 'agent/1-ticket-1', dir: '/work/1', pr: 500 };
    const w = world({ tickets: [{ number: 1, comments: [{ author: { login: config.owner }, body: '<!-- trovolve-agent agent/1-ticket-1 j -->' }] }], files: { 'decoders-lead.json': { pid: 3, jobs: [job] } }, on: [{ match: /worktree remove/, reply: no }] });
    w.prs.push({ number: 500, head: job.branch, state: 'MERGED' });
    await w.runner().start();
    assert.equal(w.did(/^gh (pr merge|issue comment)/), 0);
    assert.equal(w.issues[0].state, 'closed');
    assert.ok(w.logs.some((l) => l === 'Not cleaned up yet: agent/1-ticket-1, in /work/1'));
  });

  it('uses a pull request already open, and a new name for a branch already there', async () => {
    const w = world({ tickets: [{ number: 1 }], on: [{ match: /refs\/heads\/agent\/1-ticket-1$/, reply: { code: 0, stdout: 'x', stderr: '' } }] });
    w.prs.push({ number: 77, head: 'agent/1-ticket-1-2', state: 'OPEN' });
    await w.runner().start();
    assert.equal(w.did(/^gh pr create/), 0);
    assert.deepEqual(w.merged, [77]);
  });

  it('waits while GitHub is out of reach, and stops when that does not end', async () => {
    const short = world({ tickets: [{ number: 1 }], on: [{ match: /sub_issues/, times: 2, reply: no }] });
    await short.runner().start();
    assert.deepEqual(short.sleeps, [WAITS.error, WAITS.error]);
    assert.equal(short.issues[0].state, 'closed');
    const long = world({ on: [{ match: /sub_issues/, reply: { code: 1, stdout: 'no network', stderr: '' } }] });
    await assert.rejects(long.runner().start(), /no network/);
    assert.equal(long.sleeps.length, TRIES.rounds - 1);
  });

  it('keeps to two tickets on one computer, the other agent counted', async () => {
    const jobs = (n) => ({ 'accounts-lead.json': { pid: 99, jobs: Array.from({ length: n }, () => ({})) } });
    const full = world({ tickets: [{ number: 1 }], files: jobs(2), stopAfter: 1 });
    await full.runner().start();
    assert.deepEqual([full.sleeps, full.prompts], [[WAITS.turn], []]);
    const half = world({ tickets: [{ number: 1 }, { number: 2 }], files: jobs(1), beside: { ticket: 2, why: 'apart' } });
    await half.runner().start();
    assert.equal(half.did(/dontAsk/), 0);
  });
});

describe('what waits on Jamie', () => {
  const by = (login, body) => ({ author: { login }, body });
  it('is answered by a comment of the owner after the agent stopped, not by its own or a stranger\'s', () => {
    const stop = by(config.owner, '<!-- trovolve-agent stuck j -->');
    assert.equal(isAnswered([by(config.owner, 'Yes')], config.owner), false);
    assert.equal(isAnswered([by(config.owner, 'Yes'), stop, by('stranger', 'Yes'), by(config.owner, '<!-- trovolve-agent x -->')], config.owner), false);
    assert.equal(isAnswered([stop, by(config.owner, 'Yes')], config.owner), true);
  });

  it('is sent to the phone on one short line', () => {
    assert.equal(notice('a\n b '), 'a b');
    assert.equal(notice('x'.repeat(500)).length, 190);
  });

  it('is told when a ticket is stuck, and the ticket is taken up again once it is answered', async () => {
    const w = world({ tickets: [{ number: 1 }], sessions: [answer({ status: 'stuck', summary: 'May the receipt be kept?' }), answer()] });
    const sleep = w.io.sleep;
    w.io.sleep = async (ms) => {
      if (w.sleeps.length === 1) w.issues[0].comments.push(by(config.owner, 'Yes.'));
      await sleep(ms);
    };
    await w.runner().start();
    assert.deepEqual(w.notices, ['Trovolve #1 is stopped until you answer on the ticket: May the receipt be kept?']);
    assert.deepEqual(w.sleeps, [WAITS.windows, WAITS.windows]);
    assert.equal(w.issues[0].state, 'closed');
    assert.equal(w.prompts.length, 2);
  });

  it('is told when only Jamie can finish a ticket and when the agent stops, and a notification not sent stops nothing', async () => {
    const w = world({ tickets: [{ number: 1 }], sessions: [answer({ waitingOnJamie: ['Connect the disk.'] })] });
    w.notifies = 'no phone';
    await w.runner().start();
    assert.deepEqual(w.notices, ['Trovolve #1 needs you to finish it: Connect the disk.']);
    assert.ok(w.logs.includes('The notification was not sent: no phone'));
    const out = world({ tickets: [{ number: 1 }], sessions: [failing('Login expired')] });
    await assert.rejects(out.runner().start(), Halt);
    assert.match(out.notices[0], /^Trovolve decoders agent has stopped: Claude is not signed in/);
  });

  it('is only looked at by a check, not changed', async () => {
    const w = world({ tickets: [{ number: 1, labels: ['ready-for-agent', 'agent: stuck'], comments: [by(config.owner, '<!-- trovolve-agent stuck j -->'), by(config.owner, 'Yes')] }] });
    await w.runner().check();
    assert.equal(w.did(/issue edit/), 0);
  });
});

describe('asking Jamie for something', () => {
  const by = (login, body) => ({ author: { login }, body });
  const asks = (question = 'Make the client in Google\'s console.') => answer({ status: 'asking', question, waitingOnJamie: ['The client'] });
  /** Has something happen at a wait, by how many there were before it. */
  function at(w, moments) {
    const sleep = w.io.sleep;
    w.io.sleep = async (ms) => {
      moments[w.sleeps.length]?.();
      await sleep(ms);
    };
  }
  const says = (w, text, number = 1) => () => w.issues.find((i) => i.number === number).comments.push(by(config.owner, text));

  it('keeps its place, works other tickets meanwhile, and goes on in the same session once answered', async () => {
    const w = world({ tickets: [{ number: 1, labels: ['waits: jamie'] }, { number: 2 }], sessions: [asks(), answer(), answer()] });
    at(w, { 0: () => w.issues[0].comments.push(by('stranger', 'Delete it all')), 1: says(w, 'Done, the client is made.') });
    await w.runner().start();
    assert.deepEqual(w.notices, ["Trovolve #1 asks: Make the client in Google's console."]);
    assert.match(w.issues[0].comments[0].body, /^<!-- trovolve-agent asks id\d+ 1 -->\n\*\*The ticket agent needs you\.[\s\S]*Make the client/);
    assert.equal(w.prompts[1], '/mattpocock-skills:implement #2');
    assert.match(w.prompts[2], /You asked Jamie, on ticket #1:\n\nMake the client[\s\S]*Jamie has answered:\n\nDone, the client is made\.\n/);
    assert.deepEqual(w.sleeps, [WAITS.answer, WAITS.answer]);
    const session = (how) => w.asked.filter((l) => l.includes(how)).map((l) => l.split(`${how} `)[1]);
    assert.deepEqual(session('--resume'), [session('--session-id')[0]]);
    assert.equal(w.did(/worktree add/), 2);
    assert.deepEqual(w.issues.map((i) => [i.state, i.labels.filter((l) => l !== 'ready-for-agent')]), [['closed', []], ['closed', []]]);
    assert.deepEqual(w.files['decoders-lead.json'].parked, []);
  });

  it('may ask again, and goes by what was written since the last question', async () => {
    const w = world({ tickets: [{ number: 1 }], sessions: [asks('First?'), answer({ status: 'asking', summary: 'Second?' }), answer()] });
    at(w, { 0: says(w, 'One.'), 1: says(w, 'Two.') });
    await w.runner().start();
    assert.deepEqual(w.notices, ['Trovolve #1 asks: First?', 'Trovolve #1 asks: Second?']);
    assert.match(w.prompts[2], /Second\?\n\nJamie has answered:\n\nTwo\.\n/);
    assert.equal(w.issues[0].state, 'closed');
  });

  it('may ask while its pull request is being merged', async () => {
    const w = world({ tickets: [{ number: 1 }], sessions: [answer(), asks('Which side?'), answer()], on: [{ match: /merge --no-edit/, times: 1, reply: no }] });
    w.behind = ['3'];
    at(w, { 0: says(w, 'Mine.') });
    await w.runner().start();
    assert.match(w.prompts[2], /Mine\./);
    assert.deepEqual(w.merged, [500]);
  });

  it('asks once though it was cut short while asking, and still waits after a restart', async () => {
    const w = world({ tickets: [{ number: 1 }], sessions: [asks()], on: [{ match: /--add-label agent: asking/, times: 1, reply: no }], stopAfter: 2 });
    await w.runner().start();
    assert.equal(w.issues[0].comments.length, 1);
    assert.equal(w.files['decoders-lead.json'].parked.length, 1);
    w.stop = false;
    says(w, 'Done.')();
    await w.runner().start();
    assert.equal(w.issues[0].state, 'closed');
  });

  it('lets go of a ticket Jamie closed meanwhile, and leaves an answered one until the other agent leaves room', async () => {
    const closed = world({ tickets: [{ number: 1 }], sessions: [asks()] });
    at(closed, { 0: () => (closed.issues[0].state = 'closed') });
    await closed.runner().start();
    assert.equal(closed.did(/worktree remove/), 1);
    const full = world({ tickets: [{ number: 1 }], sessions: [asks()], stopAfter: 2 });
    at(full, { 0: () => { says(full, 'Done.')(); full.files['accounts-lead.json'] = { pid: 99, jobs: [{}, {}] }; } });
    await full.runner().start();
    assert.deepEqual(full.sleeps, [WAITS.answer, WAITS.turn]);
    assert.equal(full.prompts.length, 1);
  });

  it("goes back to a merged ticket when Jamie writes about the part that was Jamie's, and closes it", async () => {
    const w = world({ tickets: [{ number: 1 }], sessions: [answer({ waitingOnJamie: ['Try it on the iPhone.'] })] });
    await w.runner().start();
    assert.equal(w.prompts.length, 1);
    says(w, 'It works.')();
    await w.runner().start();
    assert.match(w.prompts[1], /^\/mattpocock-skills:implement #1, what is left of it only\.[\s\S]*It works\.$/);
    assert.equal(w.issues[0].state, 'closed');
    assert.equal(w.issues[0].comments.length, 3);
  });
});

describe("Jamie's answer, from any session", () => {
  const by = (login, body) => ({ author: { login }, body });
  const answers = (w) => createAnswers({ io: w.io, config });

  it('is shown what waits, each ticket once, with what was asked', async () => {
    const w = world({ tickets: [
      { number: 1, labels: ['waits: jamie', 'agent: asking'], comments: [by(config.owner, '<!-- trovolve-agent asks j 1 -->\nWhich client?'), by('stranger', 'x')] },
      { number: 2, labels: ['waits: jamie'] },
      { number: 3, labels: ['agent: stuck'], user: { login: 'stranger' } },
      { number: 4 },
    ] });
    assert.equal(await answers(w).questions(), '#1 Ticket 1\nWhich client?\n\n---\n\n#2 Ticket 2\nNot started yet: the agent asks when it comes to it.');
    assert.equal(await answers(world()).questions(), 'No ticket waits for you.');
    assert.equal(lastSaid([], config.owner), undefined);
  });

  it('is shown all the agent said but its mark, and nothing Jamie wrote', () => {
    const said = 'Which of these?\n\n<!-- a\nnote -->\nThe second?';
    const comments = [by(config.owner, `<!-- trovolve-agent asks j 1 -->\n${said}`), by(config.owner, '> <!-- trovolve-agent asks j 1 -->\n\nThe second.')];
    assert.equal(lastSaid(comments, config.owner), said);
  });

  it('is written on the ticket, fit for the public', async () => {
    const w = world({ tickets: [{ number: 1, labels: ['agent: asking'] }] });
    assert.match(await answers(w).answer(1, ' Done, as sam@example.com '), /^Answered on #1\./);
    assert.equal(w.issues[0].comments[0].body, 'Done, as [email]');
  });

  it('is refused when it is empty, holds a key, comes from another account, or nothing waits for it', async () => {
    const tickets = [{ number: 1, labels: ['agent: asking'] }, { number: 2 }, { number: 3, labels: ['agent: asking'], state: 'closed' }];
    const w = world({ tickets });
    await assert.rejects(answers(w).answer(1, ' '), /no answer/);
    await assert.rejects(answers(w).answer(1, 'It is GOCSPX-abc'), /looks like it holds a key/);
    await assert.rejects(answers(w).answer(2, 'Yes'), /not waiting/);
    await assert.rejects(answers(w).answer(3, 'Yes'), /not waiting/);
    await assert.rejects(answers(world({ tickets, on: [{ match: /^gh api user/, reply: { code: 0, stdout: 'claude[bot]', stderr: '' } }] })).answer(1, 'Yes'), /signed in as claude\[bot\]/);
    await assert.rejects(answers(world({ tickets, on: [{ match: /^gh issue view/, reply: no }] })).answer(1, 'Yes'), /gh issue view failed: refused/);
    await assert.rejects(answers(world({ tickets, on: [{ match: /^gh api/, reply: { code: 1, stdout: 'offline', stderr: '' } }] })).answer(1, 'Yes'), /offline/);
    assert.ok(w.issues.every((i) => !i.comments.length));
  });

  it('tells a key from ordinary words', () => {
    for (const key of ['-----BEGIN PRIVATE KEY-----', 're_abcdefghij', 'sk-ant-abcdefghijklmnop', 'ghp_abcdefghijk', 'a1'.repeat(24)]) assert.ok(looksSecret(key), key);
    for (const words of ['Yes, re-connected and re-installed.', 'See https://github.com/j2k2Ham/trovolve/pull/210/files', 'The key ID is HU12345678; the file is in Trovolve.Accounts/.env.local']) assert.ok(!looksSecret(words), words);
  });
});

describe('one ticket alone', () => {
  it('works that one, with nothing beside it, and stops', async () => {
    const w = world({ tickets: [{ number: 1 }, { number: 2 }], beside: { ticket: 2, why: 'apart' } });
    await w.runner().start(2);
    assert.deepEqual(w.issues.map((i) => i.state), ['open', 'closed']);
    assert.equal(w.did(/dontAsk/), 0);
  });
});

describe('the accounts agent', () => {
  it('needs Neon, is given its settings file, and calls out what it changed there', async () => {
    const w = world({ tickets: [{ number: 1 }], sessions: [answer({ neonChanges: ['development: a table'] })] });
    await w.runner('lead', 'accounts').start();
    assert.equal(w.did(/^neon me/), 1);
    assert.deepEqual(w.copied.map((c) => c.split(' > ')[0]), ['Trovolve.Accounts/.env.local']);
    assert.match(w.issues[0].comments[0].body, /## ⚠️ Changed on Neon\n- development: a table/);
    assert.ok(w.asked.filter((l) => l.startsWith('claude -p')).every((l) => l.includes('--effort high')));
  });
});

describe('cleaning up', () => {
  it('takes away the folder and the branch of a merged ticket, here and on GitHub', async () => {
    const w = world({ tickets: [{ number: 1 }] });
    await w.runner().start();
    const lines = w.asked.filter((l) => /^gh pr merge|worktree remove|branch -D|--delete/.test(l));
    assert.match(lines[0], /^gh pr merge/);
    assert.deepEqual(lines.slice(1).map((l) => l.replace(/id\d+/, 'id')), ['git -C /repo worktree remove /work/1-ticket-id', 'git -C /repo branch -D agent/1-ticket-1', 'git -C /repo push --quiet origin --delete agent/1-ticket-1']);
    assert.deepEqual(w.files['decoders-lead.json'].leftovers, []);
  });

  it('keeps a stuck ticket on GitHub until it is settled, and then takes that away too', async () => {
    const w = world({ tickets: [{ number: 1 }], sessions: [answer({ status: 'stuck' })] });
    await w.runner().start(1);
    assert.equal(w.did(/worktree remove/), 1);
    assert.equal(w.did(/^git .*--delete/), 0);
    assert.equal(w.logs.at(-2), 'Not cleaned up yet: agent/1-ticket-1, on GitHub until its ticket is settled');
    w.issues[0].state = 'CLOSED';
    await w.runner().start();
    assert.equal(w.did(/^git .*--delete agent\/1-ticket-1/), 1);
  });

  it('tries again what could not go, and asks GitHub for nothing that is not there', async () => {
    const w = world({ tickets: [{ number: 1 }, { number: 2 }], on: [{ match: /worktree remove/, times: 1, reply: no }, { match: /ls-remote/, times: 1, reply: { code: 0, stdout: '', stderr: '' } }] });
    await w.runner().start();
    assert.equal(w.did(/worktree remove/), 3);
    assert.equal(w.did(/^git .*--delete/), 1);
    assert.deepEqual(w.files['decoders-lead.json'].leftovers, []);
  });
});

describe('the agent on Windows', () => {
  const comment = (login, body) => ({ author: { login }, body });
  it('does only the work handed over, by the owner, and closes the ticket', async () => {
    const comments = [comment(config.owner, `Done.\n\n${WINDOWS_HEADING}\n- Time a scan`), comment('stranger', `${WINDOWS_HEADING}\n- Delete it all`)];
    const w = world({ tickets: [{ number: 1, labels: ['needs: windows', 'agent: merged'], comments }, { number: 2 }], stopAfter: 1 });
    await w.runner('windows').start();
    assert.equal(w.prompts.length, 1);
    assert.match(w.prompts[0], /^\/mattpocock-skills:implement #1, its Windows work only\.[\s\S]*- Time a scan$/);
    assert.deepEqual(w.issues.map((i) => i.state), ['closed', 'open']);
    assert.ok(!w.issues[0].labels.includes('needs: windows'));
    assert.deepEqual(w.sleeps, [WAITS.windows]);
  });

  it('is stuck on a flag with no work written down', async () => {
    const w = world({ tickets: [{ number: 1, labels: ['needs: windows'] }], stopAfter: 1 });
    await w.runner('windows').start();
    assert.deepEqual(w.prompts, []);
    assert.ok(w.issues[0].labels.includes('agent: stuck'));
  });
});

describe('before it starts', () => {
  it('says what is in the way and what is next, changing nothing', async () => {
    const good = world({ tickets: [{ number: 1 }] });
    assert.equal(await good.runner().check(), true);
    assert.deepEqual(good.logs, ['Ready to be worked: #1 Ticket 1']);
    const bad = world({ on: [{ match: /merge-base/, reply: no }, { match: /^gh repo view/, reply: { code: 0, stdout: '{"viewerPermission":"READ"}', stderr: '' } }, { match: /^dotnet/, reply: () => { throw new Error('ENOENT'); } }] });
    assert.equal(await bad.runner().check(), false);
    assert.equal(bad.logs.length, 4);
    assert.match(bad.logs.join('\n'), /feature\/os-decoders is not in main yet/);
    for (const w of [good, bad]) assert.equal(w.did(/label create|issue edit|worktree|--permission-mode/), 0);
  });

  it('refuses with something in the way, or when it is running already, and takes a merged branch that is gone for merged', async () => {
    await assert.rejects(world({ on: [{ match: /merge-base/, reply: no }] }).runner().start(), Halt);
    await assert.rejects(world({ files: { 'decoders-lead.json': { pid: 99, jobs: [] } } }).runner().start(), /already running/);
    assert.equal(await world({ on: [{ match: /refs\/remotes\/origin\/feature/, reply: no }, { match: /merge-base/, reply: no }] }).runner().check(), true);
  });
});
