# Security notes

## In place

- **Sessions:** HttpOnly, SameSite=Strict cookies, Secure outside Development. A password or role change ends other
  sessions within a minute.
- **CSRF:** every state-changing API request needs a token, including sign-in.
- **Passwords:** ASP.NET Core Identity hashing, 10 to 128 characters. Eight failures lock an account for 10 minutes.
- **Account discovery:** registering, resending and resetting give the same response whether or not an account exists.
- **Emailed links:** built from `App:PublicUrl`, never from the request's Host header. Tokens sit in the URL fragment,
  which stays out of server logs, and expire after 2 hours.
- **Rate limits:** 20 account requests per minute per IP address (`RateLimiting__AuthRequestsPerMinute`).
- **Headers:** a Content Security Policy without inline scripts, `nosniff`, no framing, no referrer.
- **Learner data:** self-service export and deletion, with a password check for deletion.

- **Answer keys:** drafts and keys are limited to administrators. Learners get an answer only by asking for it, for a
  published question. API responses are not cached.
- **Question text:** shown as plain text with simple formatting, never as HTML. References must use https.
- **Publishing:** needs the Admin role and five confirmed checks. An import cannot publish.

## Before a public launch

- [ ] Phase 3: refuse a study reveal while the same question is in the learner's open assessment.
- [ ] Choose an email provider; set up SPF, DKIM and DMARC; test confirmation and reset messages.
- [ ] Behind a proxy, set `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true`. Otherwise all visitors share one rate limit.
      Make sure the app can be reached only through that proxy, because the setting trusts the header it sends.
- [ ] Restrict `AllowedHosts` to the real domain.
- [ ] Restrict database access: the `DataProtectionKeys` table holds the unencrypted keys that sign sessions.
- [ ] Decide on backups and retention. Deleting an account does not remove it from existing backups.
- [ ] Extend export and deletion to every new kind of learner data.
- [ ] Get an independent security review.
