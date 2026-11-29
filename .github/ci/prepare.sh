#!/usr/bin/env bash
# Repo-specific CI setup, called by ci.yml after it restores and before it builds.
#
#   prepare.sh build              in the "Build Solution" job
#   prepare.sh test <test-name>   in each "Tests: <test-name>" matrix job
#
# ci.yml is Owned by the repo-ci-baseline Template and is overwritten on every
# Apply; this file is Seed, so it belongs to the repo. Put what only this repo
# needs here: tools the build runs (for example `corepack enable` for pnpm),
# images to pull or projects to publish before a test project runs. To pass
# environment variables to the later steps, append NAME=value lines to
# "$GITHUB_ENV".
#
# The test name comes from a file name in the PR, so treat it as data: quote
# it and never eval it.
set -euo pipefail

job="${1:?usage: prepare.sh build|test [test-name]}"
test_name="${2:-}"

# Building src/Web runs the Tailwind CSS build through pnpm, and every test
# project builds it too. Under CI the csproj skips its own `pnpm install`, so
# install here. Corepack provides the pnpm version pinned by "packageManager"
# in src/Web/package.json. The csproj's TailwindPnpmInstall target still
# runs under CI unless its stamp is newer than pnpm-lock.yaml, so touch it.
install_pnpm_packages() {
  export COREPACK_ENABLE_DOWNLOAD_PROMPT=0
  corepack enable
  (cd src/Web && pnpm install --frozen-lockfile && touch node_modules/.install-stamp)
}

# Sourced, so shellcheck run on this file alone (as the gate runs it) can't
# follow it; it checks sandcastle.sh on its own.
# shellcheck disable=SC1091
source "$(dirname "$0")/sandcastle.sh"

# Sandcastle's orchestration code (.sandcastle/): type-check it and run its
# tests. On a PR, only when it changes what the tests read (see sandcastle.sh),
# as the local gate's .github/ci/gate-checks.sh does. On any other run (a push
# to main, a manual run) or without an origin/main to compare with, always:
# there HEAD is main, so the diff would always be empty. The tests run on the
# runner's own Node, which strips the types itself.
sandcastle_tests() {
  local base
  if [[ "${GITHUB_EVENT_NAME-}" == pull_request ]] \
    && base="$(git merge-base HEAD origin/main 2>/dev/null)" \
    && ! sandcastle_changed_since "$base"; then
    echo "No Sandcastle or root package changes to test."
    return
  fi
  run_sandcastle_tests
}

# The build job and the test jobs whose project references the AppHost build
# it, and its build sets up the Aspire CLI bundle with dnx (see expose-dnx.sh).
# Every job runs this, which changes nothing where dnx is already on PATH, so
# a new test project that starts the AppHost needs no change here.
expose_dnx() {
  bash "$(dirname "${BASH_SOURCE[0]}")/expose-dnx.sh"
}

case "$job" in
  build) install_pnpm_packages; expose_dnx; sandcastle_tests ;;
  test) : "$test_name"; install_pnpm_packages; expose_dnx ;;
  *) echo "prepare.sh: unknown job '$job'" >&2; exit 2 ;;
esac
