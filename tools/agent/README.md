# The ticket agents

A program that works tickets with nobody watching. Each ticket gets a new Claude session, started with `/mattpocock-skills:implement #<number>`, and a branch of its own from `main`. When GitHub's checks pass it is merged, the ticket is closed, and the next one starts.

There are two agents: **decoders** (the tickets under #169) and **accounts** (those under #190). Both are the same program, with the same instructions (`instructions.md`) and settings (`shared.json`). Each has one small file in `agents/` that says only what is different about it: its parent issue, the branches that must be in `main` first, and rules of its own. The accounts agent may change Trovolve's accounts project on Neon, `development` first and `production` only where a ticket names it. Every change there is called out on the ticket. It buys nothing, submits nothing to a store and emails nobody. A new file there is a new agent.

| Computer | What it does |
|---|---|
| Mac | Starts tickets, in their parent's order, and works them. |
| Windows PC | Waits for tickets a Mac has flagged `needs: windows`, and does only that work. It never starts a ticket. |

The program sees which computer it is on; there is nothing to choose.

## Using it

On a Mac, plugged in and with the lid open:

```sh
sh tools/agent/start-mac.sh decoders
```

On the Windows PC:

```powershell
tools\agent\start-windows.ps1 decoders
```

To work one ticket alone and stop: `sh tools/agent/start-mac.sh decoders --only 182`.

**Notices on your phone.** In a second window, on each computer, open the companion and leave it open:

```sh
node tools/agent/agent.mjs notices
```

It is a small Claude session with Remote Control on, the only kind that can reach the Claude app. It costs nothing while it waits. You are told only of what waits on you: a question, a stuck ticket, work only you can do, and an agent that has stopped. Try it with `node tools/agent/agent.mjs ping`, then leave that window alone: nothing is pushed while you are typing in it. Notices wait while it is closed, and the ticket always says the same.

## Answering from your phone

When a ticket needs you, the agent writes on it what to do or decide, tells your phone, and puts the ticket aside with its session, folder and branch. It works other tickets meanwhile. Once you have answered it goes on in the same session, before starting anything new: within 2 minutes when it has nothing else to do, otherwise when the ticket it is on is finished.

Answer in whichever way suits. All of them end as a comment of yours on the ticket, which is the only thing an agent believes.

- **In the session that sent the notice**, "Trovolve notices" in the Claude app: say the answer.
- **In a new session on your own computer:** keep `claude remote-control` running in this folder there, then in the Claude app open Code, pick the computer and the folder, and say "answer the ticket agent on #202: the client is made".
- **In a new cloud session** on this repository: say the same. It works if GitHub knows that session as you; if not, it says so and changes nothing.
- **In GitHub's app:** write a comment on the ticket.

"What is waiting on me?" in either new session lists the questions. Tickets are public, so never send a key or password: put it in a file on the computer, and say that it is there.

## Every command

| Command | What it does |
|---|---|
| `node tools/agent/agent.mjs questions` | Lists the tickets waiting for you, with what each asks. |
| `node tools/agent/agent.mjs answer 202 "Done."` | Writes your answer on the ticket. |
| `node tools/agent/agent.mjs check decoders` | Says what is in the way and what would be worked next. Changes nothing on GitHub. |
| `node tools/agent/agent.mjs status decoders` | Says which tickets it is on. |
| `node tools/agent/agent.mjs stop decoders` | Stops it once those tickets are finished. |

Ctrl+C, a restart or a power cut loses nothing: started again, it carries on in the same session. It keeps where it is, its logs and its working folders in `.trovolve-agent` in your home folder.

**Each computer needs** Node 24 or later, git, the .NET SDK, `gh` signed in as an administrator of the repository, and Claude Code signed in with the plugin `mattpocock-skills@claude-plugins-official`. `check` looks for all of these but Node's version. The accounts agent also needs the Neon command signed in (`npm install -g neon`, `neon auth`), and `Trovolve.Accounts/.env.local`, which git ignores, copied to that computer by hand.

Sessions run at high effort (`effort` in `shared.json`).

## Which tickets it takes

A ticket is started when it is a sub-issue of the agent's parent, was written by the owner, has the label `ready-for-agent` or `waits: jamie`, and everything it is blocked by is closed or `agent: merged`.

It takes one at a time. A second runs beside it only when Claude, having read the code, finds that neither touches what the other does; both are then merged before anything new starts. The two agents share that limit of two on one computer.

A ticket labelled `waits: jamie` has work only you can do. The agent does the rest and asks for your part. Where its work is in `main` already (`agent: merged`), it goes back to the ticket when you write on it.

## What it leaves on a ticket

A comment with what was done, the decisions made, what you should confirm, and what was and was not checked. To answer later, look for the label `needs: jamie`; closed tickets can have it too.

| Label | Meaning |
|---|---|
| `needs: windows` | Waits for the Windows PC |
| `needs: jamie` | Has questions for you |
| `waits: jamie` | Has work only you can do; stays open until that is done |
| `agent: merged` | Its work is in `main`, and it is open only for the rest |
| `agent: asking` | Waits for your answer, and then goes on where it was |
| `agent: stuck` | The agent stopped on it, and says why. Answer in a comment to have it tried again |

## Cleaning up

Once a ticket's work is in `main`, the agent takes away its folder with everything built in it, its branch on the computer and its branch on GitHub. The merged pull request keeps every commit. It touches only what it wrote down as its own.

- A stuck ticket's folder goes too, but its branch stays on GitHub until the ticket is closed.
- A folder with work not committed is never taken away.
- What cannot go yet, such as a file still open on Windows, is tried again after the next ticket. What is left at the end is named in the log.

The agent's log and Claude's record of each session stay, so you can look back at them.

## When something goes wrong

- **The plan's limit:** it tries the same session again every 15 minutes until the limit has reset.
- **A failed check or test:** the ticket's own session is given the failure and fixes it, even one that failed before its work, then the checks run again. After six tries the ticket is stuck. A failed check is never merged past, and a test is never weakened to pass.
- **No Mac at GitHub:** a cancelled check is asked for again every 30 minutes.
- **A stuck ticket** holds up those that depend on it, and no others. Answer in a comment on the ticket: the agent sees it within 10 minutes and starts the ticket again with your answer. A Mac with nothing else to do waits for it.
- **Claude signed out:** the program stops and says so. Sign in and start it again.

A session cannot push, open or merge a pull request, or close a ticket: only the program does, in `runner.mjs`. Sessions run in Claude Code's auto mode, where what would need your approval is refused.
