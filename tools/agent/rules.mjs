// What the ticket agents decide, with nothing here touching the computer or GitHub: see README.md.

/** The labels the agents put on tickets, with what each means. */
export const LABELS = {
  'needs: windows': 'The Mac has done its part; the rest can only be done on a Windows PC',
  'needs: jamie': 'Has questions for Jamie to answer',
  'waits: jamie': 'Has work only Jamie can do, so it stays open',
  'agent: merged': "The agent's work is in main, and the ticket stays open for the rest",
  'agent: asking': 'The agent waits here for Jamie to answer or do something, and then goes on',
  'agent: stuck': 'The agent stopped on this one; answer on the ticket to have it tried again',
};

/** What starts the comment that hands work to the Windows PC. */
export const WINDOWS_HEADING = '## Work for Windows';

const list = { type: 'array', items: { type: 'string' } };

/** The answer every session must give. */
export const ANSWER = {
  type: 'object',
  properties: {
    status: { type: 'string', enum: ['done', 'asking', 'stuck'] },
    question: { type: 'string' },
    summary: { type: 'string' },
    decisions: list,
    confirm: list,
    checked: list,
    notChecked: list,
    neonChanges: list,
    windowsWork: list,
    waitingOnJamie: list,
    followUps: list,
  },
  required: ['status', 'question', 'summary', 'decisions', 'confirm', 'checked', 'notChecked', 'neonChanges', 'windowsWork', 'waitingOnJamie', 'followUps'],
};

/** Which part a computer plays: a Mac leads, a Windows PC does only what a Mac has handed over. */
export function roleOf(platform) {
  if (platform === 'darwin') return 'lead';
  if (platform === 'win32') return 'windows';
  throw new Error(`The ticket agents run on a Mac or a Windows PC, not on ${platform}.`);
}

/** Whether a ticket no longer holds up those that depend on it. */
export const isIn = (ticket) => ticket.state === 'closed' || ticket.labels.includes('agent: merged');

/** Whether an agent has stopped on a ticket until Jamie answers. */
const isHeld = (ticket) => ticket.labels.includes('agent: stuck') || ticket.labels.includes('agent: asking');

/** Whether a ticket's work is in main and only Jamie's part is left, so that Jamie's word on it is worth another look. */
export const waitsForJamie = (ticket) => ticket.state === 'open' && ['agent: merged', 'waits: jamie'].every((l) => ticket.labels.includes(l)) && !ticket.labels.includes('needs: windows') && !isHeld(ticket);

/** The tickets a Mac may start, in their parent's order: those with work only Jamie can do among them, as the agent asks for it. */
export const startable = (tickets, owner) =>
  tickets.filter((t) => t.author === owner && ((t.reply && waitsForJamie(t)) || (!isIn(t) && ['ready-for-agent', 'waits: jamie'].some((l) => t.labels.includes(l)) && !isHeld(t) && t.blockers.every(isIn))));

/** The tickets a Windows PC may take: only those a Mac has flagged. */
export const forWindows = (tickets, owner) =>
  tickets.filter((t) => t.state === 'open' && t.author === owner && t.labels.includes('needs: windows') && !isHeld(t));

/** A branch's name from its ticket: "agent/182-iphone-pictures-read". */
export function branchName(issue, title, role) {
  const words = title.toLowerCase().replace(/[^a-z0-9]+/g, ' ').trim().split(' ').slice(0, 6).join('-');
  return `agent/${issue}-${role === 'windows' ? 'windows-' : ''}${words}`;
}

/** What became of a session's call: an answer, the plan's limit reached, not signed in, no such session, or another error. */
export function readSession({ code, stdout, stderr }) {
  let said;
  try {
    said = JSON.parse(stdout);
  } catch {
    said = { is_error: true, result: `${stderr}\n${stdout}` };
  }
  if (code === 0 && !said.is_error && said.structured_output) return { kind: 'answer', answer: said.structured_output };
  const text = String(said.result ?? said.subtype ?? '').trim();
  if (/No conversation found/i.test(text)) return { kind: 'unknown', text };
  if (said.api_error_status === 429 || /(usage|session|weekly|hourly|opus|sonnet) limit|limit reached|resets \w/i.test(text)) return { kind: 'limit', text };
  if (said.api_error_status === 401 || /not logged in|please run \/login|login expired|invalid api key/i.test(text)) return { kind: 'signedOut', text };
  return { kind: 'error', text };
}

const FAILED = ['failure', 'timed_out', 'startup_failure', 'action_required'];

/** How a commit's checks stand: { state: 'waiting' | 'passed' | 'failed' | 'cancelled', runs }. */
export function judge(runs, checks, wanted) {
  const latest = new Map();
  for (const run of [...runs].sort((a, b) => a.databaseId - b.databaseId)) latest.set(`${run.workflowName}|${run.event}`, run);
  const all = [...latest.values()];
  const failed = all.filter((r) => FAILED.includes(r.conclusion));
  if (failed.length) return { state: 'failed', runs: failed };
  const missing = wanted.some((name) => !all.some((r) => r.workflowName === name && r.event === 'pull_request'));
  if (missing || all.some((r) => r.status !== 'completed')) return { state: 'waiting', runs: [] };
  const cancelled = all.filter((r) => r.conclusion === 'cancelled');
  if (cancelled.length) return { state: 'cancelled', runs: cancelled };
  const refused = checks.filter((c) => c.bucket === 'fail' || c.bucket === 'cancel');
  if (refused.length) return { state: 'failed', runs: refused.map((c) => ({ workflowName: c.name })) };
  return checks.some((c) => c.bucket === 'pending') || !checks.length ? { state: 'waiting', runs: [] } : { state: 'passed', runs: [] };
}

/** Text fit for a public ticket: no folder of the person's own, no email address, and nobody notified by an @. */
export function forPublic(text, home) {
  // The same folder however it is written: C:\Users\…, C:/Users/… or Git Bash's /c/Users/….
  const parts = home.split(/[\\/]+/).filter((part) => part && !/^[a-z]:$/i.test(part)).map((part) => part.replace(/[.*+?^${}()|[\]\\]/g, '\\$&'));
  return text
    .replace(new RegExp(`(?:[a-z]:|/[a-z](?=/))?[\\\\/]+${parts.join('[\\\\/]+')}`, 'gi'), '~')
    .replace(/[\w.+-]+@[\w-]+\.[\w.-]+/g, '[email]')
    .replace(/@(?=\w)/g, '@\u200b');
}

const section = (heading, items) => (items.length ? `\n\n${heading}\n${items.map((item) => `- ${item}`).join('\n')}` : '');

/** The report left on the ticket. The mark finds it again, so that it is never written twice. */
export function report({ answer, pr, role, mark }) {
  const where = role === 'windows' ? 'on Windows' : 'on the Mac';
  return (
    `<!-- ${mark} -->\n**Worked by the ticket agent ${where}.** ${pr ? `Merged by pull request #${pr}.` : 'Nothing in the code changed.'}\n\n${answer.summary}` +
    section('## ⚠️ Changed on Neon', answer.neonChanges) +
    section('## Decisions made', answer.decisions) +
    section('## For Jamie to confirm', answer.confirm) +
    section('## Only Jamie can do', answer.waitingOnJamie) +
    section('## Checked', answer.checked) +
    section('## Not checked', answer.notChecked) +
    section('## Work found for another ticket', answer.followUps) +
    section(WINDOWS_HEADING, answer.windowsWork)
  );
}

/** What starts every comment of the agents', which are written from Jamie's own account. */
const MARK = '<!-- trovolve-agent';

/** What the owner has written since the agent's last comment with a mark in it; nothing when there is none, or no such comment. */
export function repliesSince(comments, owner, mark = MARK) {
  const asked = comments.findLastIndex((c) => c.author.login === owner && c.body.includes(mark));
  return asked < 0 ? '' : comments.slice(asked + 1).filter((c) => c.author.login === owner && !c.body.includes(MARK)).map((c) => c.body.trim()).join('\n\n');
}

/** Whether the owner has answered since the agent stopped on a ticket. */
export const isAnswered = (comments, owner) => repliesSince(comments, owner, `${MARK} stuck`) !== '';

/** The last thing the agents said on a ticket, without its mark, which is the whole of its first line. */
export const lastSaid = (comments, owner) => comments.findLast((c) => c.author.login === owner && c.body.startsWith(MARK))?.body.split('\n').slice(1).join('\n').trim();

/** The comment that asks Jamie for something, while the agent waits. */
export const asking = (question, mark) =>
  `<!-- ${mark} -->\n**The ticket agent needs you.** It keeps its place, and goes on from there once you have answered.\n\n${question}\n\n**To answer:** write a comment here, reply in the Claude session that sent the notice, or start a new one and say "answer the ticket agent on" with this ticket's number. This page is public: put no key or password in an answer.`;

/** Whether text holds what must never be on a public ticket: a private key, a service's secret, or anything as long and random as one. */
export const looksSecret = (text) => /-----BEGIN|GOCSPX-|\b(?:re|whsec|napi|npg|gh[pousr]|github_pat)_\w{8,}|\bsk-[\w-]{16,}|[\w+=-]{48,}/.test(text);

/** A notification for a phone: one line, short enough not to be cut. */
export const notice = (text) => text.replace(/\s+/g, ' ').trim().replace(/^(.{189}).{10,}$/, '$1…');

/** What a finished ticket's labels become, and whether it is closed. */
export function ending({ answer, role, labels }) {
  const add = [];
  const remove = role === 'windows' ? ['needs: windows'] : [];
  // A Mac's session had the whole ticket before it, Jamie's part too; one on Windows only its own.
  const waited = labels.includes('waits: jamie');
  if (role === 'lead' && waited && !answer.waitingOnJamie.length) remove.push('waits: jamie');
  if (answer.confirm.length) add.push('needs: jamie');
  if (answer.waitingOnJamie.length) add.push('waits: jamie');
  const windows = role === 'lead' && answer.windowsWork.length > 0;
  if (windows) add.push('needs: windows');
  const open = windows || answer.waitingOnJamie.length > 0 || (role === 'windows' && waited);
  if (open) add.push('agent: merged');
  return { add, remove, close: !open };
}
