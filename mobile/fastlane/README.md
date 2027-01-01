# Google Play releases

An `app-v*` tag starts `.github/workflows/app-release.yml`, which builds and signs the app, uploads it to
**internal testing** and, once the owner approves, sends that same build to **production**.

## Release a version

1. In a PR: bump `version:` in `pubspec.yaml` (also the number after `+`, which Google Play never accepts twice)
   and `AppConfig.appVersion`, and write `metadata/android/{en-US,es-ES}/changelogs/<number after +>.txt`, of at
   most 500 characters. Run the `play-policy-insights` skill.
2. Check that production runs an API with everything the new version calls.
3. After merging, tag `main`:

   ```bash
   git switch main && git pull --ff-only
   git tag app-v1.2.0 && git push origin app-v1.2.0
   ```

4. Install it from internal testing and try it.
5. Approve the `google-play-production` deployment in the run. Google reviews it before publishing it.
6. Keep the signed bundle: `gh run download <run id> -D ~/yuzuy-releases`.

To drop a version, reject the deployment: until then the next release waits in the queue. A fix needs a new
version and a new number.

The store listing (texts and images) is not part of a release. `bundle exec fastlane metadata` syncs it.

## Setup

Only needed once. Nothing here is a stored Google key: GitHub proves who it is with a token that lasts minutes
(Workload Identity Federation), and Google only accepts it from this repository's `app-v*` tags and from the two
environments below.

**Google Cloud**, in [Cloud Shell](https://shell.cloud.google.com), inside the project to use:

```bash
PROJECT=$(gcloud config get-value project)
NUMBER=$(gcloud projects describe "$PROJECT" --format='value(projectNumber)')
ACCOUNT="play-release@$PROJECT.iam.gserviceaccount.com"
REPO='chelomama-dev@105872623/yuzuy@1478102047'   # names and IDs, as GitHub writes them in its tokens

gcloud services enable androidpublisher.googleapis.com iamcredentials.googleapis.com sts.googleapis.com
gcloud iam service-accounts create play-release --display-name='Google Play releases'
gcloud iam workload-identity-pools create github --location=global
gcloud iam workload-identity-pools providers create-oidc yuzuy --location=global \
  --workload-identity-pool=github --issuer-uri=https://token.actions.githubusercontent.com \
  --attribute-mapping='google.subject=assertion.sub' \
  --attribute-condition="assertion.repository_id == '1478102047' && assertion.ref.startsWith('refs/tags/app-v')"
for ENVIRONMENT in google-play google-play-production; do
  gcloud iam service-accounts add-iam-policy-binding "$ACCOUNT" --role=roles/iam.workloadIdentityUser \
    --member="principal://iam.googleapis.com/projects/$NUMBER/locations/global/workloadIdentityPools/github/subject/repo:$REPO:environment:$ENVIRONMENT"
done

echo "GOOGLE_SERVICE_ACCOUNT=$ACCOUNT"
echo "GOOGLE_WORKLOAD_IDENTITY_PROVIDER=projects/$NUMBER/locations/global/workloadIdentityPools/github/providers/yuzuy"
```

**Play Console** → *Users and permissions* → *Invite new users*: the service account's email, with access to this
app only and the permissions to view it, release to testing tracks and release to production.

**GitHub**: two environments that only accept `app-v*` tags.

| Environment | Reviewer | Variables | Secrets |
|---|---|---|---|
| `google-play` | none | the two values above | `UPLOAD_KEYSTORE_BASE64`, `UPLOAD_STORE_PASSWORD`, `UPLOAD_KEY_ALIAS`, `UPLOAD_KEY_PASSWORD`, `GOOGLE_SERVICES_BASE64` (`android/app/google-services.json`), `APP_CONFIG_BASE64` (`config/azure.json`) |
| `google-play-production` | the owner | the two values above | none |

The upload key is not the key that signs what people install: Google keeps that one, and a lost or leaked upload
key can be replaced from Play Console.
