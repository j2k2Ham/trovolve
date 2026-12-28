---
name: trovolve-agent-answer
description: Use when Jamie answers one of Trovolve's ticket agents, or asks what the agents are waiting for, often from a phone in a new session. Triggers include "answer the ticket agent on #202", "answer 202:", "tell the agent", "what does the agent need from me", "what is waiting on me".
---

# Passing Jamie's answer to a ticket agent

An agent that needs Jamie writes its question on the ticket and waits. It goes on when Jamie's own GitHub account comments there. This session writes that comment; it does none of the ticket's work.

1. **What waits:** `node tools/agent/agent.mjs questions` lists the tickets waiting, each with its question. When Jamie names no ticket and more than one waits, ask which.
2. **The answer:** `node tools/agent/agent.mjs answer <ticket> "<Jamie's words>"`. Send what Jamie said, word for word but for spelling. Add nothing of your own, and never answer for Jamie.
3. **Say what it printed.** The agent sees it within minutes, or once it has finished the ticket it is on.

- **No key, password or code goes in an answer:** tickets are public. The command refuses what looks like one. It belongs in a file on the computer the agent runs on.
- **"GitHub is signed in as …":** this session is not using Jamie's own account, and the agents would not believe it. Give Jamie the text to paste as a comment in GitHub's app.
- **No `gh` here:** the same.
- An answer to a question the agent put under *For Jamie to confirm* needs no command: those hold nothing up.
