# Fastlane — Google Play Publishing

Yuzuy uses `fastlane supply` to upload signed Android App Bundles (`.aab`) and
sync Play Store listing metadata from `mobile/fastlane/metadata/android/`.

> **Zero secrets in git:** never commit `android/key.properties`, `*.jks` /
> `*.keystore`, or `fastlane/play-service-account.json`.

## 1. One-time release keystore setup

Generate an upload keystore **outside** the repository (or keep it gitignored):

```bash
keytool -genkey -v \
  -keystore ~/yuzuy-upload-keystore.jks \
  -keyalg RSA -keysize 2048 -validity 10000 \
  -alias yuzuy-upload
```

Create `mobile/android/key.properties` (gitignored):

```properties
storeFile=/home/<user>/yuzuy-upload-keystore.jks
storePassword=<store-password>
keyAlias=yuzuy-upload
keyPassword=<key-password>
```

In CI, pass the same four values as `YUZUY_UPLOAD_STORE_FILE`,
`YUZUY_UPLOAD_STORE_PASSWORD`, `YUZUY_UPLOAD_KEY_ALIAS`, and
`YUZUY_UPLOAD_KEY_PASSWORD`.

## 2. One-time Google Play Console setup

1. Create the app (`dev.chelomama.yuzuy`) in Google Play Console and enable
   **Play App Signing**.
2. Build and upload the **first** signed `.aab` manually to the **Internal
   testing** track:
   ```bash
   cd mobile
   flutter build appbundle --release --dart-define-from-file=config/azure.json
   ```
3. In Google Cloud Console, enable the **Google Play Android Developer API**,
   create a **Service Account**, download its JSON key to
   `mobile/fastlane/play-service-account.json` (gitignored), and grant it
   release permissions in Play Console (*Users and permissions*).

## 3. Daily Fastlane commands (from `mobile/`)

`build_aab` and `internal` also copy the bundle to `~/yuzuy-releases/yuzuy-<version>.aab` (change it with
`YUZUY_RELEASES_DIR`). After a manual `flutter build appbundle`, copy it there yourself.

```bash
bundle install
bundle exec fastlane internal               # build + upload AAB to internal track
bundle exec fastlane metadata               # sync store listing texts & images
bundle exec fastlane promote_to_beta        # promote internal -> beta
bundle exec fastlane promote_to_production rollout:0.2
```
