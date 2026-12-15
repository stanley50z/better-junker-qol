# GitHub Issues

Track requests and specs in [Better Junker QoL issues](https://github.com/stanley50z/better-junker-qol/issues). Run the [GitHub CLI](https://cli.github.com/) inside the checkout so it resolves the repository from `origin`.

| Task | Command |
| --- | --- |
| Create an issue | `gh issue create --title "..." --body-file <path>` |
| Read a ticket | `gh issue view <number> --comments` |
| List open tickets | `gh issue list --state open --json number,title,body,labels,comments` |
| Comment | `gh issue comment <number> --body "..."` |
| Change labels | `gh issue edit <number> --add-label "..." --remove-label "..."` |
| Close with a reason | `gh issue close <number> --comment "..."` |

Filter the list with `--label` or `--state` as needed. See [triage labels](triage-labels.md) for the vocabulary.

## Pull requests as a triage surface

**PRs as a request surface: no.**

Issues and pull requests share a numbering sequence. Check `gh pr view <number>` when the reference is ambiguous.

## Wayfinding

Use an issue labeled `wayfinder:map` for notes, decisions and open questions. Link child issues as sub-issues or list them in the map's task list. Each child points back to the map and carries a `wayfinder:<type>` label for research, prototyping, grilling or implementation.

Record dependencies with GitHub's issue dependency links. Take the first unassigned open child in map order with no open blockers. Assign it to the working developer, then close it with a link to the result and record the decision on the map.
