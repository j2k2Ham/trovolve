// The steps a ticket agent takes, one ticket after another. Everything it does to the world goes through `io` (system.mjs).
import { ANSWER, LABELS, WINDOWS_HEADING, asking, branchName, ending, forPublic, forWindows, isAnswered, isIn, judge, lastSaid, looksSecret, notice, readSession, repliesSince, report, startable, waitsForJamie } from './rules.mjs';

const MINUTE = 60_000;
/** How long to wait: for the plan's limit to reset, after an error, between looks at the checks, and before asking for a cancelled check again; and between looks for Jamie's answer. */
export const WAITS = { limit: 15 * MINUTE, error: 5 * MINUTE, checks: MINUTE, rerun: 30 * MINUTE, windows: 10 * MINUTE, turn: 5 * MINUTE, answer: 2 * MINUTE };
/** How often each thing is tried before a ticket is called stuck. */
export const TRIES = { errors: 10, fixes: 6, reruns: 12, checks: 8 * 60, rounds: 12 };

/** What a session may not do, as the program does it. */
const DENIED = ['git push', 'gh pr create', 'gh pr merge', 'gh issue close', 'gh workflow run'].flatMap((c) => [`Bash(${c}:*)`, `PowerShell(${c}:*)`]);

/** One ticket that cannot go on by itself. The others do. */
export class Stuck extends Error {}
/** One ticket that waits for Jamie, and then goes on from where it is. */
class Asking extends Error {}
/** The whole agent has to stop, and carries on from here when started again. */
export class Halt extends Error {}

/** One agent on one computer: `check` looks without changing anything, `start` works until nothing is left. */
export function createRunner({ io, config, name, role }) {
  const agent = config.agents[name];
  const key = `${name}-${role}`;
  const file = `${key}.json`;
  const state = { jobs: [], parked: [], leftovers: [], ...io.read(file), pid: io.pid };
  const save = () => io.write(file, state);
  let merging = Promise.resolve();
  /** The one ticket to work, when only one was asked for. */
  let only;
  /** Whether a ticket waits for Jamie's answer. */
  let waiting = false;

  async function run(command, args, options = {}) {
    const done = await io.run(command, args, options);
    if (done.code !== 0) throw new Error(`${command} ${args.slice(0, 3).join(' ')} failed: ${(done.stderr || done.stdout).trim()}`);
    return done.stdout.trim();
  }
  const git = (dir, ...args) => run('git', ['-C', dir, ...args]);
  const gh = (...args) => run('gh', args);
  const ghJson = async (...args) => JSON.parse(await gh(...args));
  const repo = ['-R', config.repo];
  const succeeds = async (...args) => (await io.run(...args)).code === 0;

  // Tickets

  const label = async (issue, add, remove = []) => {
    const args = [...add.flatMap((l) => ['--add-label', l]), ...remove.flatMap((l) => ['--remove-label', l])];
    if (args.length) await gh('issue', 'edit', String(issue), ...repo, ...args);
  };

  const ticket = (issue) => ({ number: issue.number, state: issue.state, title: issue.title, body: issue.body ?? '', author: issue.user.login, labels: issue.labels.map((l) => l.name) });

  async function tickets() {
    const found = (await ghJson('api', `repos/${config.repo}/issues/${agent.parent}/sub_issues?per_page=100`)).map(ticket);
    await Promise.all(found.map(async (one) => {
      const asks = one.state === 'open' ? await ghJson('api', `repos/${config.repo}/issues/${one.number}/dependencies/blocked_by?per_page=100`) : [];
      one.blockers = asks.map(ticket);
    }));
    return found;
  }

  /** What this computer may take on next. */
  async function ready(changing) {
    const all = (await tickets()).filter((t) => (!only || t.number === only) && !state.parked.some((job) => job.issue === t.number));
    waiting = false;
    for (const one of all.filter((t) => t.state === 'open' && t.labels.includes('agent: stuck'))) {
      const { comments } = await ghJson('issue', 'view', String(one.number), ...repo, '--json', 'comments');
      if (!isAnswered(comments, config.owner)) {
        waiting = true;
      } else if (changing) {
        io.log(`#${one.number}: answered, so it is tried again.`);
        await label(one.number, [], ['agent: stuck']);
        one.labels = one.labels.filter((l) => l !== 'agent: stuck');
      }
    }
    if (role === 'lead') for (const one of all.filter(waitsForJamie)) one.reply = repliesSince((await ghJson('issue', 'view', String(one.number), ...repo, '--json', 'comments')).comments, config.owner);
    return role === 'lead' ? startable(all, config.owner) : forWindows(all, config.owner);
  }

  /** The work a Mac handed over, from the owner's own newest comment: anybody may comment on a public ticket. */
  async function windowsWork(issue) {
    const { comments } = await ghJson('issue', 'view', String(issue), ...repo, '--json', 'comments');
    const handed = comments.filter((c) => c.author.login === config.owner && c.body.includes(WINDOWS_HEADING)).at(-1);
    if (!handed) throw new Stuck(`The ticket is labelled "needs: windows", but no comment of ${config.owner}'s has "${WINDOWS_HEADING}".`);
    return handed.body.slice(handed.body.indexOf(WINDOWS_HEADING) + WINDOWS_HEADING.length).trim();
  }

  // Sessions

  /** One call to Claude, in a folder, with what it answered or why it did not. */
  async function call({ dir, prompt, args }) {
    return readSession(await io.run('claude', ['-p', '--effort', config.effort, '--permission-prompts', 'none', '--strict-mcp-config', '--output-format', 'json', ...args], { cwd: dir, input: prompt }));
  }

  /** Asks a ticket's own session, going on after the plan's limit resets, however long that takes. */
  async function ask(job, prompt) {
    const carryOn = `Carry on with ticket #${job.issue} from where you stopped. What you were last asked:\n\n${prompt}`;
    let errors = 0;
    let text = job.started ? carryOn : prompt;
    for (;;) {
      const resuming = Boolean(job.started);
      if (!resuming) job.session = io.id();
      job.started = true;
      save();
      const args = ['--permission-mode', 'auto', '--json-schema', JSON.stringify(ANSWER), '--append-system-prompt-file', io.instructions(name, [...agent.rules], config.owner), '--settings', JSON.stringify({ permissions: { deny: DENIED } }), '--name', `#${job.issue} ${job.title}`];
      const said = await call({ dir: job.dir, prompt: text, args: [...args, resuming ? '--resume' : '--session-id', job.session] });
      if (said.kind === 'answer') return said.answer;
      if (said.kind === 'signedOut') throw new Halt(`Claude is not signed in on this computer: ${said.text}`);
      if (said.kind === 'unknown') {
        job.started = false;
        text = prompt;
      } else {
        text = carryOn;
      }
      if (said.kind === 'limit') {
        io.log(`#${job.issue}: your plan's limit is reached (${said.text}). Trying again every 15 minutes.`);
        await io.sleep(WAITS.limit);
        continue;
      }
      if (++errors >= TRIES.errors) throw new Stuck(`Claude's session failed ${errors} times. The last time it said: ${said.text}`);
      io.log(`#${job.issue}: the session stopped (${said.text}). Trying again in 5 minutes.`);
      await io.sleep(WAITS.error);
    }
  }

  /** Sends a ticket's session back to put something right, a few times at most. */
  async function fix(job, prompt) {
    job.fixes += 1;
    if (job.fixes > TRIES.fixes) throw new Stuck(`Still not right after ${TRIES.fixes} tries. The last thing asked for: ${prompt}`);
    save();
    await answered(job, prompt);
  }

  /** Has the session answer, and holds it to a folder with everything committed. */
  async function answered(job, prompt) {
    const answer = await ask(job, prompt);
    if (answer.status === 'stuck') throw new Stuck(answer.summary);
    // What an earlier answer listed still stands, unless this one says it again. What waited on Jamie may be settled since.
    for (const [part, value] of Object.entries(answer)) {
      job.answer[part] = Array.isArray(value) && part !== 'waitingOnJamie' ? [...new Set([...(job.answer[part] ?? []), ...value])] : value;
    }
    job.reply = undefined;
    job.question = answer.status === 'asking' ? answer.question || answer.summary : undefined;
    if (job.question) job.asks = (job.asks ?? 0) + 1;
    save();
    if (job.question) throw new Asking();
    if (await git(job.dir, 'status', '--porcelain')) await fix(job, 'Files are changed but not committed. Commit what belongs to the ticket and take away what does not, then answer again.');
  }

  /** Gives a session Jamie's answer to what it asked. False when there is none to give. */
  async function takeReply(job) {
    if (!job.reply) return false;
    await answered(job, `You asked Jamie, on ticket #${job.issue}:\n\n${job.question}\n\nJamie has answered:\n\n${job.reply}\n\nGo on from there, on the branch you are on. Should you not remember it, read the ticket with its comments and what the branch holds already.`);
    return true;
  }

  /** Which one of the other tickets can be worked beside the first, or none. */
  async function beside(first, others) {
    const told = [first, ...others].map((t) => `## #${t.number} ${t.title}\n\n${t.body}`).join('\n\n');
    const schema = { type: 'object', properties: { ticket: { type: 'number' }, why: { type: 'string' } }, required: ['ticket', 'why'] };
    const prompt = `Ticket #${first.number} is about to be worked in a branch of its own. Which one of the others below could be worked at the same time in another branch, without either touching the code, tests or behaviour the other changes or relies on? Look at the code before deciding. STEPS.md, the README and the guide do not count. If you are not sure of any, answer 0. Change nothing.\n\n${told}`;
    const said = await call({ dir: io.root, prompt, args: ['--permission-mode', 'dontAsk', '--json-schema', JSON.stringify(schema)] });
    if (said.kind !== 'answer') return undefined;
    io.log(`Beside #${first.number}: ${said.answer.ticket || 'nothing'} (${said.answer.why})`);
    return others.find((t) => t.number === said.answer.ticket);
  }

  // Working one ticket

  async function branchFor(issue, title) {
    const base = branchName(issue, title, role);
    const there = (ref) => succeeds('git', ['-C', io.root, 'rev-parse', '--verify', '--quiet', ref]);
    let branch = base;
    for (let n = 2; (await there(`refs/heads/${branch}`)) || (await there(`refs/remotes/origin/${branch}`)); n += 1) branch = `${base}-${n}`;
    return branch;
  }

  async function work(job) {
    if (!job.branch) {
      await git(io.root, 'fetch', '--quiet', 'origin');
      const branch = await branchFor(job.issue, job.title);
      const dir = io.folder(branch.replace('agent/', '').split('-').slice(0, 2).join('-') + `-${io.id().slice(0, 4)}`);
      await git(io.root, 'worktree', 'add', '--quiet', '-b', branch, dir, 'origin/main');
      for (const one of agent.copies ?? []) io.copy(one, dir);
      Object.assign(job, { branch, dir });
      save();
    }
    const only = role === 'windows' ? `, its Windows work only. The rest is done and in main. What to do here:\n\n${await windowsWork(job.issue)}` : '';
    const rest = job.more ? `, what is left of it only. The rest is done and in main. What Jamie has written on the ticket since:\n\n${job.more}` : only;
    if (!(await takeReply(job))) await answered(job, `/mattpocock-skills:implement #${job.issue}${rest}`);
    const commits = Number(await git(job.dir, 'rev-list', '--count', 'origin/main..HEAD'));
    job.phase = commits ? 'merge' : 'report';
    save();
  }

  /** Takes in what main has gained, the session settling what the two changed alike. */
  async function takeInMain(job) {
    await git(io.root, 'fetch', '--quiet', 'origin');
    if ((await git(job.dir, 'rev-list', '--count', 'HEAD..origin/main')) === '0') return false;
    if (!(await succeeds('git', ['-C', job.dir, 'merge', '--no-edit', 'origin/main']))) {
      await fix(job, 'main has moved on, and merging origin/main into this branch left conflicts, which are in the folder now. Settle them keeping what both sides meant, run the checks they touch, commit the merge, then answer again.');
    }
    return true;
  }

  async function checksOf(job, sha) {
    let reruns = 0;
    for (let looks = 0; looks < TRIES.checks; looks += 1) {
      const runs = await ghJson('run', 'list', ...repo, '--commit', sha, '--limit', '50', '--json', 'databaseId,workflowName,status,conclusion,event');
      // gh leaves with an error while a check fails or runs, and prints them all the same.
      const checks = JSON.parse((await io.run('gh', ['pr', 'checks', String(job.pr), ...repo, '--json', 'name,bucket'], {})).stdout || '[]');
      const stand = judge(runs, checks, config.workflows);
      if (stand.state === 'passed' || stand.state === 'failed') return stand;
      if (stand.state === 'cancelled') {
        if (++reruns > TRIES.reruns) break;
        io.log(`#${job.issue}: GitHub cancelled ${stand.runs.map((r) => r.workflowName).join(' and ')}, most often for want of a Mac. Asking again in 30 minutes.`);
        await io.sleep(WAITS.rerun);
        for (const one of stand.runs) await io.run('gh', ['run', 'rerun', String(one.databaseId), ...repo, '--failed'], {});
      }
      await io.sleep(WAITS.checks);
    }
    throw new Stuck(`GitHub's checks on pull request #${job.pr} never finished.`);
  }

  const isMerged = async (job) => Boolean(job.pr) && (await ghJson('pr', 'view', String(job.pr), ...repo, '--json', 'state')).state === 'MERGED';

  async function merge(job) {
    await takeReply(job);
    while (!(await isMerged(job))) {
      await takeInMain(job);
      await git(job.dir, 'push', '--quiet', 'origin', `HEAD:refs/heads/${job.branch}`);
      if (!job.pr) {
        const open = await ghJson('pr', 'list', ...repo, '--head', job.branch, '--state', 'open', '--json', 'number');
        if (!open.length) {
          const body = `Part of #${job.issue}.\n\n${forPublic(job.answer.summary, io.home)}\n\n🤖 Generated with [Claude Code](https://claude.com/claude-code)`;
          await gh('pr', 'create', ...repo, '--base', 'main', '--head', job.branch, '--title', `${job.title} (#${job.issue})`, '--body', body);
        }
        job.pr = (open[0] ?? (await ghJson('pr', 'list', ...repo, '--head', job.branch, '--state', 'open', '--json', 'number'))[0]).number;
        save();
        io.log(`#${job.issue}: pull request #${job.pr}, waiting for GitHub's checks.`);
      }
      const sha = await git(job.dir, 'rev-parse', 'HEAD');
      const stand = await checksOf(job, sha);
      if (stand.state === 'failed') {
        const runs = stand.runs.map((r) => `- ${r.workflowName}${r.databaseId ? ` (gh run view ${r.databaseId} --log-failed)` : ''}`).join('\n');
        await fix(job, `GitHub's checks failed on pull request #${job.pr}:\n${runs}\n\nFix every one of them, failing tests included, whether this work caused it or it failed before: the pull request cannot be merged otherwise. Find the real cause. Where the test itself is at fault, fix the test, but never skip, delete or weaken one to get past it. Run the checks you touched, commit, then answer again.`);
        continue;
      }
      // Something else merged meanwhile: what was checked is not what would be merged.
      await git(io.root, 'fetch', '--quiet', 'origin');
      if ((await git(job.dir, 'rev-list', '--count', 'HEAD..origin/main')) !== '0') continue;
      // --admin passes over the approving review the repository asks for, as Jamie allowed (2026-12-26): only here, with every check passed.
      await gh('pr', 'merge', String(job.pr), ...repo, '--merge', '--admin', '--match-head-commit', sha);
    }
    job.phase = 'report';
    save();
  }

  async function comment(issue, mark, body) {
    const { comments, labels } = await ghJson('issue', 'view', String(issue), ...repo, '--json', 'comments,labels');
    if (!comments.some((c) => c.body.includes(mark))) await gh('issue', 'comment', String(issue), ...repo, '--body', forPublic(body, io.home));
    return labels.map((l) => l.name);
  }

  async function finish(job) {
    const mark = `trovolve-agent ${job.branch} ${job.id}`;
    const labels = await comment(job.issue, mark, report({ answer: job.answer, pr: job.pr, role, mark }));
    const end = ending({ answer: job.answer, role, labels });
    await label(job.issue, end.add, end.remove);
    if (end.close) await gh('issue', 'close', String(job.issue), ...repo);
    if (job.answer.waitingOnJamie.length) await tell(`#${job.issue} needs you to finish it: ${job.answer.waitingOnJamie[0]}`);
    state.leftovers.push({ issue: job.issue, branch: job.branch, dir: job.dir, done: true });
    save();
    io.log(`#${job.issue}: ${end.close ? 'done and closed' : `done here, and open for the rest (${end.add.join(', ')})`}.`);
  }

  /** A notification for Jamie, only for what waits on them. One that cannot be sent stops nothing: the ticket says the same. */
  async function tell(text) {
    const problem = await io.notify(notice(forPublic(`Trovolve ${text}`, io.home)));
    if (problem) io.log(`The notification was not sent: ${problem}`);
  }

  /** Puts a ticket aside with its question on it, its session, folder and branch kept, so that the others go on meanwhile. */
  async function park(job) {
    io.log(`#${job.issue}: asks Jamie. ${job.question}`);
    const mark = `trovolve-agent asks ${job.id} ${job.asks}`;
    await comment(job.issue, mark, asking(job.question, mark));
    await label(job.issue, ['agent: asking']);
    await tell(`#${job.issue} asks: ${job.question}`);
    state.parked.push(job);
  }

  /** The first ticket put aside that Jamie has answered. One Jamie closed meanwhile is let go. */
  async function answeredByJamie() {
    for (const job of [...state.parked]) {
      const { state: stands, comments } = await ghJson('issue', 'view', String(job.issue), ...repo, '--json', 'state,comments');
      const reply = repliesSince(comments, config.owner, `trovolve-agent asks ${job.id} ${job.asks}`);
      if (stands.toLowerCase() === 'closed') {
        io.log(`#${job.issue}: closed by Jamie while it waited, so it is let go.`);
        state.parked = state.parked.filter((other) => other !== job);
        state.leftovers.push({ issue: job.issue, branch: job.branch, dir: job.dir, done: true });
        await cleanUp();
      } else if (reply) {
        return { job, reply };
      }
    }
    return undefined;
  }

  async function giveUp(job, why) {
    io.log(`#${job.issue}: stuck. ${why}`);
    // What there is of it is kept where Jamie can read it.
    const pushed = await succeeds('git', ['-C', job.dir, 'push', '--quiet', 'origin', `HEAD:refs/heads/${job.branch}`]);
    const mark = `trovolve-agent stuck ${job.id}`;
    await comment(job.issue, mark, `<!-- ${mark} -->\n**The ticket agent stopped on this one.** Nothing of it was merged by this try${pushed ? `; what there is waits on the branch \`${job.branch}\`` : ''}.\n\n${why}\n\n**To have it tried again, answer in a comment here.** The agent sees it within minutes while it runs, or when it is next started.`);
    await label(job.issue, ['agent: stuck']);
    await tell(`#${job.issue} is stopped until you answer on the ticket: ${why}`);
    // Its folder may go, as the branch is on GitHub; the branch is kept for Jamie until the ticket is settled.
    if (pushed) state.leftovers.push({ issue: job.issue, branch: job.branch, dir: job.dir, done: false });
    save();
  }

  /**
   * Takes away what finished tickets left: their folder with all that was built in it, their branch here and on GitHub.
   * Only what this agent wrote down as its own. What cannot go yet, as a file still open on Windows, is tried again later.
   */
  async function cleanUp() {
    const left = [];
    for (const one of state.leftovers) {
      // Without --force, so that a folder with work not committed stays.
      if (one.dir && (await succeeds('git', ['-C', io.root, 'worktree', 'remove', one.dir]))) {
        one.dir = undefined;
        await io.run('git', ['-C', io.root, 'branch', '-D', one.branch]);
      }
      if (!one.done) {
        const { state: stands, labels } = await ghJson('issue', 'view', String(one.issue), ...repo, '--json', 'state,labels');
        one.done = isIn({ state: stands.toLowerCase(), labels: labels.map((l) => l.name) });
      }
      if (one.done && !one.gone) {
        const there = await git(io.root, 'ls-remote', '--heads', 'origin', `refs/heads/${one.branch}`);
        one.gone = !there || (await succeeds('git', ['-C', io.root, 'push', '--quiet', 'origin', '--delete', one.branch]));
      }
      if (one.dir || !one.gone) left.push(one);
      else io.log(`#${one.issue}: cleaned up ${one.branch}, here and on GitHub.`);
    }
    state.leftovers = left;
    save();
  }

  /** One at a time: each merge has to be checked against what the last one brought. */
  function inTurn(step) {
    const mine = merging.then(step);
    merging = mine.catch(() => {});
    return mine;
  }

  async function finishTicket(job) {
    try {
      // Cut short between asking and putting it aside.
      if (job.question && !job.reply) throw new Asking();
      if (job.phase === 'work') await work(job);
      if (job.phase === 'merge') await inTurn(() => merge(job));
      await finish(job);
    } catch (error) {
      if (error instanceof Asking) await park(job);
      else if (error instanceof Stuck) await giveUp(job, error.message);
      else throw error;
    }
    state.jobs = state.jobs.filter((other) => other !== job);
    save();
  }

  // The whole agent

  /** How many tickets the other agents on this computer are working. */
  const othersWorking = () =>
    Object.keys(config.agents).filter((other) => other !== name).map((other) => io.read(`${other}-${role}.json`)).filter((s) => s?.pid && io.alive(s.pid)).reduce((sum, s) => sum + s.jobs.length, 0);

  /** What to work next: a ticket Jamie has answered before any new one. Undefined while the other agents leave no room. */
  async function choose() {
    const back = await answeredByJamie();
    const found = back ? [] : await ready(true);
    if (!back && !found.length) return [];
    const room = (role === 'lead' ? config.atOnce : 1) - othersWorking();
    if (room < 1) return undefined;
    if (back) {
      await label(back.job.issue, [], ['agent: asking']);
      back.job.reply = back.reply;
      state.parked = state.parked.filter((other) => other !== back.job);
      io.log(`#${back.job.issue}: answered, so it goes on.`);
      return [back.job];
    }
    const [first, ...others] = found;
    const second = !only && room > 1 && others.length ? await beside(first, others) : undefined;
    const chosen = second ? [first, second] : [first];
    io.log(`Starting ${chosen.map((t) => `#${t.number} ${t.title}`).join(' and ')}.`);
    return chosen.map((t) => ({ id: io.id(), issue: t.number, title: t.title, more: t.reply, phase: 'work', fixes: 0, answer: {} }));
  }

  /** Everything that would keep the agent from working, each in words. */
  async function problems() {
    const wrong = [];
    const need = async (says, command, args, test = () => true) => {
      const done = await io.run(command, args, {}).catch((error) => ({ code: 1, stdout: '', stderr: error.message }));
      if (done.code !== 0 || !test(done.stdout)) wrong.push(says);
    };
    await Promise.all([
      need('GitHub: sign in with "gh auth login", as somebody who administers the repository.', 'gh', ['repo', 'view', config.repo, '--json', 'viewerPermission'], (out) => out.includes('"ADMIN"')),
      need('Claude: sign in with "claude auth login".', 'claude', ['auth', 'status', '--text']),
      need('Claude: the plugin mattpocock-skills is not installed. In Claude Code: /plugin install mattpocock-skills@claude-plugins-official', 'claude', ['plugin', 'list'], (out) => out.includes('mattpocock-skills@claude-plugins-official')),
      need('.NET: "dotnet" does not run.', 'dotnet', ['--version']),
      ...(agent.needs ?? []).map((n) => need(n.says, n.command, n.args)),
      need('git: a fetch from GitHub failed.', 'git', ['-C', io.root, 'fetch', '--quiet', 'origin']),
    ]);
    for (const branch of agent.needsInMain) {
      const there = await succeeds('git', ['-C', io.root, 'rev-parse', '--verify', '--quiet', `refs/remotes/origin/${branch}`]);
      if (there && !(await succeeds('git', ['-C', io.root, 'merge-base', '--is-ancestor', `origin/${branch}`, 'origin/main']))) wrong.push(`${branch} is not in main yet, and these tickets are built on it.`);
    }
    return wrong;
  }

  return {
    /** Says what is in the way and what would be worked next. Changes nothing. */
    async check() {
      const wrong = await problems();
      for (const one of wrong) io.log(`In the way: ${one}`);
      const next = await ready();
      io.log(next.length ? `Ready to be worked: ${next.map((t) => `#${t.number} ${t.title}`).join('; ')}` : 'No ticket is ready to be worked.');
      return !wrong.length;
    },

    /** Works until nothing is left (a Mac) or until stopped (a Windows PC, which waits for what a Mac hands over). */
    async start(ticketAlone) {
      only = ticketAlone;
      const running = io.read(file)?.pid;
      if (running && running !== io.pid && io.alive(running)) throw new Halt(`This agent is already running here (process ${running}).`);
      const wrong = await problems();
      if (wrong.length) throw new Halt(wrong.join('\n'));
      io.stopAsked(key, true);
      save();
      for (const [one, about] of Object.entries(LABELS)) await gh('label', 'create', one, ...repo, '--description', about, '--color', 'BFD4F2', '--force');
      let failures = 0;
      for (;;) {
        let batch;
        try {
          // A batch cut short is finished first, and nothing new starts until all of it is done.
          const ended = await Promise.allSettled(state.jobs.map(finishTicket));
          const broke = ended.find((e) => e.status === 'rejected');
          if (broke) throw broke.reason;
          await cleanUp();
          if (io.stopAsked(key)) return io.log('Stopped, as asked.');
          batch = await choose();
          failures = 0;
        } catch (error) {
          // GitHub or the network out of reach for a while: every step can be taken again from what was written down.
          if (error instanceof Halt || ++failures >= TRIES.rounds) {
            await tell(`${name} agent has stopped: ${error.message}`);
            throw error;
          }
          io.log(`${error.message} Trying again in 5 minutes.`);
          await io.sleep(WAITS.error);
          continue;
        }
        if (batch === undefined) {
          await io.sleep(WAITS.turn);
        } else if (batch.length) {
          state.jobs = batch;
          save();
        } else if (role === 'lead' && (only || !waiting) && !state.parked.length) {
          for (const one of state.leftovers) io.log(`Not cleaned up yet: ${one.branch}${one.dir ? `, in ${one.dir}` : ', on GitHub until its ticket is settled'}`);
          return io.log('Nothing is left that can be started.');
        } else {
          await io.sleep(state.parked.length ? WAITS.answer : WAITS.windows);
        }
      }
    },
  };
}

/** Jamie's side: what the agents ask, and an answer given. Works on any computer with `gh` signed in, a session on a phone's included. */
export function createAnswers({ io, config }) {
  const repo = ['-R', config.repo];
  async function gh(...args) {
    const done = await io.run('gh', args, {});
    if (done.code !== 0) throw new Halt(`GitHub: gh ${args.slice(0, 2).join(' ')} failed: ${(done.stderr || done.stdout).trim()}`);
    return done.stdout.trim();
  }
  const ASKING = ['agent: asking', 'agent: stuck', 'waits: jamie'];
  return {
    /** Every open ticket that waits for Jamie, with what was last said on it. */
    async questions() {
      const found = (await Promise.all(ASKING.map((l) => gh('issue', 'list', ...repo, '--state', 'open', '--label', l, '--json', 'number,title,author,comments')))).flatMap((l) => JSON.parse(l));
      const each = new Map(found.filter((t) => t.author.login === config.owner).map((t) => [t.number, t]));
      return [...each.values()].map((t) => `#${t.number} ${t.title}\n${lastSaid(t.comments, config.owner) ?? 'Not started yet: the agent asks when it comes to it.'}`).join('\n\n---\n\n') || 'No ticket waits for you.';
    },

    /** Writes Jamie's answer on the ticket, where the agent looks for it. */
    async answer(number, text) {
      if (!text.trim()) throw new Halt('There is no answer to give.');
      if (looksSecret(text)) throw new Halt('Not sent: this looks like it holds a key or a password, and tickets are public. Put it in a file on the computer the agent runs on, and answer with where it is.');
      const who = await gh('api', 'user', '--jq', '.login');
      if (who !== config.owner) throw new Halt(`Not sent: GitHub is signed in as ${who} here, and the agents believe only ${config.owner}. Write it as a comment on the ticket in GitHub's own app instead.`);
      const { state, labels } = JSON.parse(await gh('issue', 'view', String(number), ...repo, '--json', 'state,labels'));
      if (state.toLowerCase() !== 'open' || !labels.some((l) => ASKING.includes(l.name))) throw new Halt(`Not sent: ticket #${number} is not waiting for an answer.`);
      await gh('issue', 'comment', String(number), ...repo, '--body', forPublic(text.trim(), io.home));
      return `Answered on #${number}. The agent goes on with it within minutes, or once it has finished the ticket it is on.`;
    },
  };
}
