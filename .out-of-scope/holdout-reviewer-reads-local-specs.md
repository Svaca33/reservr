# holdout-reviewer reading specs from the local checkout

Letting `holdout-reviewer` read `docs/specs/` and `GLOSSARY.md` from the working directory's checkout, instead of fetching them through `gh` from the branch it is given.

## Why

The reviewer judges the tests by the spec of the branch its prompt names, not by whatever the local checkout happens to hold.

## Sources

- Retro of `ship-0009-change-reservation-note`, prepare of run 50285086506 (https://github.com/Svaca33/reservr/actions/runs/50285086506): sibling specs fetched whole through `gh api`.
