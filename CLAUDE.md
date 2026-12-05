# CLAUDE.md

## Project vision

WriteUp is a privacy-first, desktop Bitcoin transaction-construction
tool built with **C#, .NET, Avalonia UI, ReactiveUI, and NBitcoin**.

Its purpose is to let users create custom **unsigned PSBTs (Partially
Signed Bitcoin Transactions)** for Bitcoin mainnet, Testnet4 and Regtest,
without ever asking the application to hold or manage private keys.

The central use case is constructing a self-spend transaction that can
include an `OP_RETURN` output. The resulting PSBT can then be exported
and passed to a compatible hardware wallet or signing application.
WriteUp prepares the transaction; the user's wallet remains responsible
for signing.

## Product goal

Make advanced Bitcoin transaction construction understandable,
predictable, and safe.

A user should be able to:

1.  Provide the public wallet information needed to construct a
    transaction, such as an extended public key (xpub), master
    fingerprint, and derivation path.
2.  Select or define the transaction parameters supported by the
    application.
3.  Add an `OP_RETURN` payload to a transaction while retaining the
    required self-spend behavior.
4.  Review the transaction details before export.
5.  Export a standards-compatible unsigned PSBT for signing outside
    WriteUp.

The application should make it difficult to misunderstand what will be
created. Clearly distinguish transaction construction from signing and
broadcasting.

## Non-goals and security boundaries

-   **Never request, import, store, derive, display, or transmit private
    keys or seed phrases.**
-   Never sign transactions. Signing belongs to the user's wallet or
    hardware wallet.
-   Do not broadcast transactions to the Bitcoin network unless this is
    explicitly introduced as a separately designed and reviewed feature.
-   Do not silently change transaction intent, outputs, amounts, fees,
    network, or derivation information.
-   Do not claim that a PSBT is safe or valid merely because it was
    successfully serialized. Validate the transaction data and explain
    relevant limitations.
-   Do not send wallet data, transaction data, or OP_RETURN contents to
    external services.
-   Avoid telemetry and external network dependencies by default. Any
    future network-dependent feature must be explicit, documented, and
    privacy-reviewed.
-   Treat xpubs and related wallet metadata as privacy-sensitive. They
    do not reveal private keys, but they can expose wallet balances and
    transaction history when combined with public blockchain data.

## Technology and architectural direction

-   **Language:** C#
-   **UI framework:** Avalonia
-   **Application pattern:** MVVM
-   **MVVM/reactivity:** ReactiveUI
-   **Bitcoin transaction and PSBT handling:** NBitcoin
-   **Supported networks:** Bitcoin mainnet (the default), Testnet4 and
    Regtest. Testnet3 is deliberately not supported.
-   **Distribution:** Windows installer built with WiX Toolset v6, plus
    Linux `.deb` and `.tar.gz` packages.
-   **License:** MIT

Keep the application modular. Prefer clear boundaries between:

-   **Presentation:** Avalonia views, view models, and UI-specific
    behavior.
-   **Application logic:** use cases and orchestration for creating,
    validating, reviewing, and exporting PSBTs.
-   **Domain concepts:** transaction intent, wallet metadata, output
    definitions, network selection, and validation rules.
-   **Infrastructure:** NBitcoin adapters, serialization, file
    import/export, and platform-specific integration.

These are architectural boundaries, not a requirement to create a
project or interface for every noun. Keep the design proportional to the
actual complexity. Do not introduce layers, abstractions, or
dependency-injection registrations without a concrete benefit.

Views should primarily describe presentation. View models should
coordinate UI state and invoke application behavior, not become
repositories for Bitcoin protocol logic. Keep transaction construction
and validation independently testable.

## Clean-code rules

### General C# practices

-   Follow the conventions already established in the repository. Do not
    introduce a competing style.
-   Use clear, intention-revealing names. Prefer explicit names over
    abbreviations.
-   Keep methods focused and small enough to understand without
    navigating through unrelated logic.
-   Keep classes cohesive and give each class one clear responsibility.
-   Prefer composition over inheritance.
-   Avoid speculative generalization, unnecessary interfaces, and
    premature abstraction.
-   Avoid duplicated business rules. Put shared rules in one
    well-defined place.
-   Use `var` when the assigned expression makes the type obvious; use
    an explicit type when it improves readability.
-   Prefer immutable data and read-only interfaces where practical.
-   Use nullable reference types and handle nullability deliberately. Do
    not silence warnings without understanding them.
-   Use `async`/`await` for genuinely asynchronous work. Do not wrap
    synchronous work in `Task.Run` without a clear reason.
-   Pass `CancellationToken` through asynchronous operations where
    cancellation is meaningful.
-   Do not use `async void` except where required by a UI event
    signature; keep such handlers thin.
-   Avoid global mutable state and service-locator patterns.
-   Do not add comments that merely repeat the code. Document intent,
    non-obvious constraints, and protocol-specific reasoning.
-   Do not swallow exceptions. Handle errors at an appropriate boundary
    and provide useful, non-sensitive feedback to the user.
-   Do not catch broad exceptions merely to keep the application
    running. If a broad catch is justified at an application boundary,
    preserve diagnostic information without exposing sensitive data.

### MVVM and ReactiveUI

-   Keep views free of business logic.
-   Keep view models focused on presentation state, validation feedback,
    and coordinating use cases.
-   Use ReactiveUI commands for user-triggered actions that need command
    state, enablement, or asynchronous execution.
-   Keep command execution paths testable and avoid putting substantial
    transaction logic inside command delegates.
-   Ensure subscriptions and observable lifetimes are disposed
    appropriately. Avoid leaking subscriptions from long-lived view
    models.
-   Derive UI state where possible instead of maintaining multiple
    mutable values that can become inconsistent.
-   Keep view models independent of concrete view controls and
    platform-specific UI APIs.
-   Do not use code-behind for application behavior. Small view-specific
    concerns may remain in code-behind when Avalonia requires or clearly
    benefits from it.

### Bitcoin and PSBT correctness

-   Use NBitcoin for Bitcoin primitives and protocol operations rather
    than reimplementing serialization, script, transaction, or PSBT
    behavior.
-   Keep network selection explicit. Never silently interpret data for
    one network as belonging to another.
-   Make the selected network clear in the UI and in exported artifacts
    where applicable. Mainnet is the default, so mainnet transactions
    move real funds: never let a user mistake one network for another.
-   Validate user input at the application boundary and validate the
    resulting transaction before export.
-   Treat derivation paths, master fingerprints, and xpubs as structured
    data. Validate their format and compatibility rather than relying on
    string manipulation.
-   Preserve the relationship between inputs, outputs, key-origin
    information, and PSBT metadata.
-   Make change/self-spend behavior explicit. Never assume an output is
    change solely because its address looks familiar.
-   Validate `OP_RETURN` payload constraints against the selected
    network, script construction rules, and the behavior supported by
    the application. Do not silently truncate or rewrite payloads.
-   Make fee and change calculations explicit and test edge cases such
    as insufficient funds, dust outputs, zero or negative values, and
    rounding.
-   Use integer satoshi amounts or NBitcoin's monetary types for Bitcoin
    values. Do not use floating-point types for money.
-   Do not assume that a PSBT will be accepted by every wallet. Prefer
    standard, interoperable PSBT data and document any wallet-specific
    limitations.
-   Never discard unknown or unrecognized PSBT data during a
    read-modify-write operation unless that behavior is deliberate,
    necessary, and clearly communicated.
-   Do not invent transaction inputs, UTXOs, confirmations, fees, or
    wallet ownership. If data is not available, request it or explain
    the limitation.
-   Keep protocol decisions separate from UI formatting and display
    logic.

### Validation and error handling

-   Validate early at input boundaries, then enforce critical invariants
    again before PSBT export.
-   Distinguish invalid user input, unavailable data, unsupported
    features, and unexpected application failures.
-   Present actionable messages. Avoid exposing stack traces, filesystem
    paths, secrets, or internal implementation details in normal UI
    messages.
-   Do not silently substitute defaults for security- or money-relevant
    values.
-   Keep validation rules deterministic and testable without launching
    the UI.

### Privacy and data handling

-   Minimize the amount of wallet metadata retained in memory and on
    disk.
-   Do not persist xpubs, fingerprints, derivation paths, transaction
    details, or OP_RETURN payloads unless persistence is an explicit
    product feature.
-   If persistence is introduced, document what is stored, why it is
    needed, where it is stored, and how the user can remove it.
-   Never include sensitive wallet or transaction information in logs,
    exception messages, analytics, or crash reports.
-   Avoid clipboard use unless directly requested by the user or
    required by an explicit workflow. Make clipboard behavior visible.
-   Use safe file handling for PSBT export: handle invalid paths,
    existing files, permissions, and interrupted writes without
    corrupting existing user data.

## Testing expectations

-   Add or update tests whenever behavior changes.
-   Prioritize unit tests for transaction construction, validation,
    fee/change calculations, network handling, derivation metadata, and
    PSBT serialization.
-   Test Bitcoin logic independently of Avalonia views and ReactiveUI
    infrastructure.
-   Include boundary and negative cases, not only happy paths.
-   Include regression tests for every fixed defect that can be
    reproduced.
-   Where possible, verify exported PSBTs by parsing them back and
    asserting the expected inputs, outputs, scripts, amounts, network
    assumptions, and key-origin metadata.
-   Use deterministic fixtures. Do not make unit tests depend on live
    blockchain services or external APIs.
-   Keep tests readable: arrange the scenario, act once, and assert the
    relevant behavior.
-   Do not weaken or delete a test simply to make a change pass.
    Understand and correct the underlying behavior.

## UI and user experience

-   Prefer a calm, focused desktop experience over a dense wallet-style
    dashboard.
-   Use plain language for Bitcoin concepts, with precise technical
    details available where they help users verify the transaction.
-   Make the selected network, outputs, amounts, fee information, and
    `OP_RETURN` data easy to review before export.
-   Clearly label the exported artifact as an unsigned PSBT.
-   Provide useful validation feedback near the relevant input.
-   Avoid destructive actions without confirmation when user data could
    be lost.
-   Do not hide important transaction details behind ambiguous labels or
    unexplained defaults.
-   Keep accessibility, keyboard navigation, and sensible window
    resizing in mind.

## Dependencies and maintainability

-   Prefer established, maintained libraries over custom implementations
    of security- or protocol-sensitive functionality.
-   Before adding a dependency, explain the concrete problem it solves
    and consider whether existing .NET, Avalonia, ReactiveUI, or
    NBitcoin functionality is sufficient.
-   Avoid dependencies that introduce unnecessary telemetry, network
    calls, large transitive dependency trees, or unclear licensing.
-   Keep package versions deliberate and compatible with the target
    framework.
-   Do not upgrade major dependencies as an unrelated side effect of a
    feature or bug fix.
-   Do not commit generated build output, local IDE state, secrets, or
    machine-specific configuration.

## Build, packaging, and platform considerations

-   Preserve support for the project's intended Windows and Linux
    distributions.
-   Keep platform-specific code isolated and avoid leaking OS
    assumptions into domain or application logic.
-   Verify relevant build and packaging paths when changing startup,
    resources, file access, or native dependencies.
-   Keep installer and package behavior predictable: clear application
    identity, versioning, install location, and uninstall behavior.
-   Do not claim a package is tested on a platform unless it has
    actually been built and verified there.

## Working rules for Claude

Before making changes:

1.  Inspect the repository structure, solution, project files, and
    existing conventions.
2.  Read the relevant implementation and tests before proposing a
    refactor.
3.  Identify the smallest change that fully solves the requested
    problem.
4.  Check whether the change affects transaction semantics, PSBT
    compatibility, privacy, or platform packaging.

While making changes:

1.  Keep changes scoped to the requested task.
2.  Preserve existing behavior unless the task explicitly changes it.
3.  Do not rewrite unrelated code or perform broad formatting passes.
4.  Do not add a dependency or abstraction without explaining its
    purpose.
5.  Do not guess missing Bitcoin data or silently choose money-related
    defaults.
6.  Keep UI, application, and Bitcoin protocol responsibilities
    separated.
7.  Update tests and documentation when behavior or user-visible
    workflows change.

Before finishing:

1.  Build the affected projects.
2.  Run the relevant test suite.
3.  Review the diff for unrelated changes, dead code, duplicated logic,
    and accidental sensitive-data logging.
4.  Check that no private keys, seed phrases, credentials, or personal
    wallet data were added to the repository.
5.  Summarize what changed, important design decisions, and the
    build/test results.
6.  State clearly if any tests, builds, or platform packages could not
    be verified.

## Guiding principle

**WriteUp constructs; the user's wallet signs.**

Correctness, privacy, interoperability, and user control take priority
over convenience or feature count. When a design choice is unclear,
prefer the simplest implementation that preserves transaction intent,
avoids handling secrets, and makes the resulting PSBT easy to inspect
and verify.
