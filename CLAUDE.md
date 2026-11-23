# PartsTable: notes for Claude

The README (status, setup, building, Rhino MCP, keeping things in sync) is loaded with this file:

@README.md

Before changing code, read SPEC.md sections 1 and 5, plus the section 3 entry for whatever you touch. SPEC.md is also the to-do list: the plan steps (section 5), the template fixes (3.11) and the open questions (section 8). Build the dialog and pages to match [wireframes/](wireframes/README.md).

## Rules

- Never kill Rhino; it may hold unsaved work. When a build needs Rhino closed, ask the user to save and close it, unless they've said you may close it through Rhino MCP.
- One plan step at a time, one commit per step, with `<Version>` bumped (SPEC section 7). Don't change the plug-in ID, the command name, or the block names and user-text keys (SPEC section 5).
- A change to measuring or formatting code isn't done until the automated check passes (SPEC section 7), or, until that check exists, the user has compared the output with hand measurements.
- The open questions are the user's to decide. Ask; don't pick an answer.
- SPEC.md records decisions, not ideas. Discuss ideas in chat, and write them in once the user decides.
- In the same commit as the work: tick what it finishes in SPEC.md, update "Where it stands" in the README if the status changed, and add any new issue or question to SPEC.md. Update the wireframes if the design changed.
- At the end of a working session, offer to commit and push.
- Keep `2-7 Standard.3dm` (the 5.7 MB office template) out of the repo. Only the blocks-only export goes in (SPEC 3.11).
