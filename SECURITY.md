# Security policy

## Supported versions

Security fixes are made on the latest release. While the project is at 0.x, there are no maintained older release lines.

## Reporting a vulnerability

Please do not open a public issue for security problems.

Report them privately in either of these ways:

- GitHub: use **Report a vulnerability** on the repository's **Security** tab (private vulnerability reporting).
- Email: danushkarmdc@gmail.com

Include the affected package and version, what you found, and steps or a sample that reproduces it. You can expect an acknowledgement within a week. Once a fix is released, the advisory is published and you are credited unless you prefer otherwise.

BACnet parsers handle untrusted network input, so malformed-packet crashes, hangs and excessive memory use are in scope.
