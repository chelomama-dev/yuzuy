# ADR 0014: Publish the code under AGPL-3.0

- **Status:** Accepted
- **Date:** 2026-12-24

## Context

The repository is public and the landing page calls Yuzuy open source, but it had no license. Without one, nobody may use, change or redistribute the code, so the claim was not true. Yuzuy may become a paid service later.

## Decision

- License the whole repository under the **GNU Affero General Public License v3.0** (`AGPL-3.0-only`), with the unmodified text in `LICENSE`.
- The copyright holder can still offer Yuzuy as a paid service, publish it in app stores or license it under other terms.
- Outside code contributions are only merged once their author has agreed to terms that keep that possible. Until those terms exist, contributions are welcome as issues.
- Do not describe Yuzuy as self-hosted: it depends on Microsoft Entra External ID and Azure services, and there is no supported way to install it elsewhere.

## Alternatives considered

- **MIT / Apache-2.0:** easier to adopt, but anyone could run a closed, modified copy as a competing service.
- **Business Source License and similar:** protects the service better, but it is not an open source license.
- **No license:** keeps every right, and makes "open source" false.

## Consequences

- Whoever offers a modified version over a network must offer its users the source code.
- Some companies don't allow AGPL dependencies. That matters little here: Yuzuy is an application, not a library.
- Copies already released under AGPL-3.0 stay under it, even if a later version changes license.
- New dependencies must be compatible with AGPL-3.0.
