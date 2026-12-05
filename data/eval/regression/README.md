# Regression set

Golden cases from real reports (ADR-0015, ADR-0023; ticket 050): what a user typed where, and what the engine must do
there. One `*.tsv` file per topic, in the format of the golden suite (`tests/golden/README.md`); cases are authored from
the report, never copied from user text, and decide on the real packs.

EvalHarness runs every file of this directory on the real packs (`eval run … --regression data/eval/regression`) and
lists each case that ends otherwise than it expects in its report. The set is empty so far; ticket 051 adds the
forbidden cases of the authored evaluation sets.
