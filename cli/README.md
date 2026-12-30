# Yuzuy CLI

`yuzuy` manages monitors, heartbeats, projects and incidents from a terminal, a CI job or an AI agent. It is one native binary: it doesn't need .NET.

## Install

Linux and macOS: run the `install.sh` of the [latest CLI release](https://github.com/chelomama-dev/yuzuy/releases). It checks the download and installs to `~/.local/bin`.

```bash
curl -fsSL https://github.com/chelomama-dev/yuzuy/releases/download/cli-v0.1.0/install.sh | sh
```

Windows: download `yuzuy-win-x64.zip` from the same page. Linux needs glibc 2.35 or later (Ubuntu 22.04, Debian 12) and OpenSSL.

`gh attestation verify <file> --repo chelomama-dev/yuzuy` proves that a download was built by this repository.

## Sign in

Create a token at [app.getyuzuy.com/access-tokens](https://app.getyuzuy.com/access-tokens) and run `yuzuy login`. A token works for one team, is read-only or read and write, and can be revoked at any time.

In CI, set `YUZUY_TOKEN` from a secret instead.

## Use

```bash
yuzuy status
yuzuy monitors create --url https://api.example.com/health --expect-status 200 --max-latency 800ms
yuzuy monitors check "Payments API"          # exits with 5 when it is down or degraded
yuzuy incidents list --status open --json    # --json works with every command
```

For example, in GitHub Actions, silence a monitor during a deploy and check it afterwards:

```yaml
- run: yuzuy monitors pause "Payments API"
- run: ./deploy.sh
- if: always()
  run: yuzuy monitors resume "Payments API"
- run: yuzuy monitors check "Payments API"
```

Exit codes: `0` fine, `1` the request failed, `2` wrong usage, `3` token missing, invalid or read-only, `4` not found, `5` down or degraded.

## AI agents

[`SKILL.md`](SKILL.md) teaches an agent to use the CLI. The binary carries the one for its version:

```bash
mkdir -p ~/.claude/skills/yuzuy && yuzuy skill > ~/.claude/skills/yuzuy/SKILL.md
```

Give an agent a read-only token unless it has to change something.

## Develop

```bash
dotnet test cli/Yuzuy.Cli.Tests
YUZUY_API_URL=http://localhost:5080 dotnet run --project cli/Yuzuy.Cli -- status
dotnet publish cli/Yuzuy.Cli -p:Aot=true -r linux-x64 -o out    # the released binary; needs clang
```

To release, set `<Version>` in `Yuzuy.Cli.csproj` and the version in the install command above and in `landing/src/i18n/home.ts`, merge, and push the tag `cli-v<version>`. The workflow leaves a draft release to publish by hand.
