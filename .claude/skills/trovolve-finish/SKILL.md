---
name: trovolve-finish
description: Use before telling Jamie a piece of Trovolve work is done, committing it, or pushing it. Covers the checks to run and measure, the documents to bring up to date, STEPS.md, how to report, and the git rules.
---

# Finishing a piece of work

## 1. Check and measure

Run what the change touched, and write down the figures it gives.

- [ ] **Service:** every test, with coverage at 100% of lines and branches (`trovolve-service`), and `dotnet build Trovolve.sln -c Release -nodeReuse:false -warnaserror` clean.
- [ ] **Page:** `npm run test:coverage` at 100%, `npx tsc --noEmit` clean, and `npm run lint` with 0 errors and no new warnings. Build the page in a copy when anything server-rendered or imported by `app/layout.tsx` changed.
- [ ] **Build tools:** their tests at 100%, with `notices/` current after any package change (`trovolve-build-tools`).
- [ ] **End to end:** for anything a person sees, `npm run app` then the affected specs, and a test of its own for something new (`trovolve-e2e`).
- [ ] **Phone apps:** when an app or its shared code changed, the app's workflow run after a push Jamie agreed to (`trovolve-phone-apps`).
- [ ] **Speed** (CLAUDE.md rule 12): nothing waits in turn that could overlap, nothing is done twice, and a change made for speed, or to what runs over a whole library, has its time before and after.
- [ ] **In the program:** tried as Jamie would use it, on a scratch copy and the largest real case that applies (`trovolve-verify`).

## 2. Bring the documents up to date

- [ ] `Trovolve.ReactUI/lib/guide.ts` when anything on screen was renamed, added or removed.
- [ ] `README.md` for behaviour and the API table.
- [ ] CLAUDE.md, or the skill concerned, when a pattern, command or trap changed. Each fact lives in one place.
- [ ] **The requirement's GitHub issue** (CLAUDE.md, *Every requirement is a GitHub issue*): update the sub-issue of the current release's parent (#98 for 1.0) the change belongs to, or add one under it, with what is now required, Jamie's decisions with their dates, its status label, and the pull request; never close it, but for a finished ticket of #169 (CLAUDE.md, the same section).

  ```sh
  gh issue list --label requirement --search "<words>" --state all          # find the one it belongs to
  gh issue edit <n> --body-file body.md --add-label "status: built" --remove-label "status: to do"
  gh issue comment <n> --body "Jamie, 2026-12-23: …"                        # a decision or change added
  gh issue create --title "…" --body-file body.md --label requirement --label "status: to do" --label "platform: iphone"
  gh api -X POST repos/j2k2Ham/trovolve/issues/98/sub_issues -F sub_issue_id=$(gh api repos/j2k2Ham/trovolve/issues/<n> --jq .id)
  ```

  A parent holds at most 100 sub-issues: once a release's parent nears that, ask Jamie how to group them.
- [ ] `STEPS.md`:
  - tick what is done and verified, and add what was found;
  - add new questions for Jamie, and decisions Jamie has not confirmed;
  - move a question Jamie answered into its step;
  - update "Where it stands", and the date at the top: the date alone, as a list of changes there puts every open pull request in conflict.

## 3. Report to Jamie

Say, plainly and with they/them for Jamie:

1. What changed.
2. What was verified, how, and the measured figures.
3. What was not verified.
4. Every decision Jamie has not confirmed.
5. What waits on Jamie.

Keep it short; the detail lives in STEPS.md and the commits.

## 4. Git

- Commit or push only when Jamie asks, and ask each time, unless Jamie has said pushes for checks are fine for the work in hand. No pull request unless asked.
- Stage the files by name. Never `git stash`: Jamie keeps uncommitted work in the tree. Never `git rm`: a partial commit once captured only the deletions.
- Leave out build output, coverage reports, `e2e/.cache` and `test-results`. Everything in `docs/` may be committed (Jamie, 2026-11-20) but `docs/registering-cloud-sign-in.md`, which git ignores.
- End each commit message with the attribution line the session gives.
