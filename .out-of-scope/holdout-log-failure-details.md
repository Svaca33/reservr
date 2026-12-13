# Failure details in the holdout log

`run.sh` printing more than the failed example IDs: whether an example passed when rerun on its own, or the exceptions the API logged while it ran, passed on to the fix-round implementer.

## Why

The failure that prompted it was deterministic and lay in the holdout test itself, so neither a rerun nor the API's exceptions would have shown it. Every further line in the holdout log also wears away the holdout's unseen status, which the log exists to protect.

## Sources

- Retro of `ship-0007-lane-renumbering-and-outages`, build of run 49131285379 (https://github.com/Svaca33/reservr/actions/runs/49131285379): the holdout log gave a fix round no cause to work from.
