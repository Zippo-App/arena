---
name: grill-me
description: Interviews the user about an idea until every decision is clear, before building it. Use for a new ability, element, game mode or other large change to Arena whose design is still open, or when the user asks to be questioned about a plan. Not for a bug, a small change or a request that is already clear.
---

# Grill Me

From [mattpocock/skills](https://github.com/mattpocock/skills) at commit `c00d736`, MIT License. It joins `grill-me` and `grilling`; the section "In Arena" is ours.

## In Arena

- Write the questions in Italian and in plain words, with no names from the code.
- Read `README.md`, the documents it lists and the data in `Assets/_Arena` first, so that no question has its answer there.
- Ask only what changes what the player sees or does. Choose the technical details yourself.
- If the user says to go ahead, take the recommended answers for what is left, list them and start.

## Method

Interview the user relentlessly until you reach a shared understanding. Map this as a **design tree**: every decision branches into the decisions that hang off it.

Work the tree in **rounds**. The **frontier** is every decision whose prerequisites are already settled: the questions you can ask _now_ without guessing at answers you haven't heard yet. Ask the whole frontier in one round: number each question and give your recommended answer. Then wait for the user's answers before the next round.

Format a round like so:

```
❓ **Q1** - **<question title>**: <question body, might be multiple paragraphs, including multiple choices>

➡️ <your recommended answer>

---

❓ **Q2** - **<question title>**: <question body, might be multiple paragraphs, including multiple choices>

➡️ <your recommended answer>
```

Word each question so "yes" accepts your recommended answer.

Each round the user answers reshapes the tree: settled decisions push the frontier outward and unblock questions that depended on them. Recompute the frontier and ask the next round. A question whose answer depends on another question still open in this round belongs to a _later_ round, not this one.

Finding _facts_ is your job, never the user's. When a frontier question needs a fact from the environment (filesystem, tools, etc.), look it up yourself; don't ask the user for anything you could look up. The _decisions_ are the user's: put each to them and wait.

The session is done when the frontier is empty: every branch of the design tree visited, every fact looked up, nothing left silently assumed. Do not act on it until the user confirms you have reached a shared understanding.
