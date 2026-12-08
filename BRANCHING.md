# Branching strategy

One service line, `main`, whose every push publishes the packages; larger roadmap items arrive as stacks of **Feature** branches that reach `main` together.

_Model: [A scalable Git branching model, Revisited](https://dekrey.net/articles/scalable-git-branching-model-revisited/)_

## Maintained service lines

**Latest version**: `main`
The only line. Each push to it publishes every NuGet and npm package whose version in `Directory.Build.props` hasn't been published yet.
_Avoid_: `master`, `develop`, `line/` branches for older versions

## Release cadence

**Per change**:
Each merged change is released on its own. A roadmap item split into several **Feature** branches is a stack that reaches `main` all at once, and only its last branch bumps versions, so no partial package is published.
_Avoid_: release candidates, scheduled batch releases

## Naming

Prefix every branch with its type. When a branch works on an issue in this repository, put the issue number before the slug, such as `bugfix/71-optional-form-binding`; otherwise use the slug alone.

**Feature**: `feature/<issue>-<slug>` or `feature/<slug>`
New or changed behaviour, such as `feature/minimal-api-bodies`. A branch in a stack depends on the branch below it, not on `main`.
_Avoid_: unprefixed branch names, ad-hoc prefixes

**Bug fix**: `bugfix/<issue>-<slug>` or `bugfix/<slug>`
A **Feature** sub-type that corrects existing behaviour without adding new behaviour.

**Chore**: `chore/<issue>-<slug>` or `chore/<slug>`
A **Feature** sub-type for changes that don't change behaviour, such as docs, examples or tests.

**Infrastructure**: `infra/<issue>-<slug>` or `infra/<slug>`
A **Feature** sub-type for CI, package updates and toolchain work.

**Integration**: `integrate/<slug-a>-<slug-b>`
Named after the slugs of the conflicting branches.
