# Security Policy

## Reporting a vulnerability

Please use [GitHub private vulnerability reporting](https://github.com/Sal-zinho/Pulse/security/advisories/new) instead of public issues or pull requests. English and Brazilian Portuguese reports are welcome.

Include the affected release or commit, Windows version, whether administrator privileges were used, the relevant feature, reproducible steps on a disposable test environment, expected versus observed behavior, and impact. Redact personal data, credentials, device identifiers and unrelated system logs. Do not test on someone else's device or upload sensitive files. Coordinate disclosure in the private report.

Use the [latest published release](https://github.com/Sal-zinho/Pulse/releases/latest) or current default branch for triage where possible. Pulse is in beta; no fixed support or remediation timeline is promised.

## System and scope

Pulse is a local Windows 10/11 x64 utility built with .NET and WPF. Its features inspect system state, apply user-selected registry, service, process, power and networking changes, manage temporary profiles and cleanup, and record restoration information. The release installer and bundled third-party tools are part of the distribution boundary.

## Threat model and security invariants

- User consent and the intended scope of a change must be preserved. A feature must not silently apply unrelated system changes or request elevated privileges unnecessarily.
- Registry, service, network and process operations must be restricted to validated targets and authorized settings. Commands and parameters must not permit injection or unexpected privilege escalation.
- Cleanup and restoration must identify the exact target, avoid unintended deletion or traversal, and report partial failures honestly. Journaling should record restorable values before mutation; it must not promise recovery of data that was permanently deleted.
- Local preferences, diagnostics and restore history must not disclose credentials or private user data to an unintended destination. Untrusted local inputs, paths and configuration must be handled safely.
- Installation, updates and bundled executables must preserve a verifiable distribution chain, respect user choice and avoid unexpected persistence or modification of unrelated files.

## Reportable findings

Examples include unauthorized system changes, privilege escalation, arbitrary file or command execution, dangerous cleanup or restore behavior, unauthorized transmission of local data, and compromised installers or dependencies. A report should establish the affected operation and practical impact.

General performance complaints, compatibility issues and requested features without security impact belong in issues. This policy does not suppress genuine findings. Pulse's documented restoration limitations and unsigned release status are not a guarantee that a particular behavior is safe; report exploitable security consequences privately.

## Português (Brasil)

Relate vulnerabilidades pelo [canal privado do GitHub](https://github.com/Sal-zinho/Pulse/security/advisories/new), sem publicar detalhes de uma falha ainda não corrigida. Informe a versão, ambiente Windows, permissões usadas, passos de reprodução em ambiente descartável e impacto. Não envie dados privados ou credenciais.
