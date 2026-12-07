# Legend-of-Sleepy-Hollow

## Rejoining a Relay session

Guests can disconnect and re-enter the host's session code with the same Unity Authentication account. While the session is active, rejoining restores the player's seat and score and follows the current scene. A host choosing Disconnect still ends the session.

## Relay on openSUSE Tumbleweed

If Relay sign-in fails with `Unable to complete SSL connection`, check the Unity Editor or Player log. This workaround applies when Unity cannot read `/etc/ssl/certs/ca-certificates.crt` and openSUSE's `/etc/ssl/ca-bundle.pem` is readable.

On the affected machine, add the missing path as a link to the system's existing CA bundle:

```sh
test -r /etc/ssl/ca-bundle.pem &&
  sudo ln -sT /etc/ssl/ca-bundle.pem /etc/ssl/certs/ca-certificates.crt
```

Restart the affected Editor or game, then retry with the host's current session code. The link preserves normal TLS certificate verification. If a system CA refresh removes the link, recreate it; don't overwrite an existing bundle or disable certificate verification.

## Git workflow

Use normal merges, not repeated squash merges, when synchronizing long-lived branches.
Normal merge commits record shared ancestry so later merges do not replay already-integrated changes.

Rider's `.idea/**/workspace.xml` is personal editor state and must stay untracked.
The existing `.idea/` ignore rule protects untracked settings, but cannot prevent conflicts while another branch still tracks them.
When integrating older branches, keep this file removed from version control; preserve local settings on disk.