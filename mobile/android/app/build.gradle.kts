import java.io.FileInputStream
import java.util.Base64
import java.util.Properties

plugins {
    id("com.android.application")
    // The Flutter Gradle Plugin must be applied after the Android and Kotlin Gradle plugins.
    id("dev.flutter.flutter-gradle-plugin")
}

// The Firebase configuration is not in this public repo (it is git-ignored).
// Without it the app builds and runs with push notifications off.
if (file("google-services.json").exists()) {
    apply(plugin = "com.google.gms.google-services")
}

val dartDefines: Map<String, String> = (project.findProperty("dart-defines") as? String)
    ?.split(",")
    ?.mapNotNull { entry ->
        runCatching { String(Base64.getDecoder().decode(entry)) }.getOrNull()
    }
    ?.mapNotNull { decoded ->
        val separatorIndex = decoded.indexOf('=')
        if (separatorIndex > 0) {
            decoded.substring(0, separatorIndex) to decoded.substring(separatorIndex + 1)
        } else {
            null
        }
    }
    ?.toMap()
    .orEmpty()

val appAuthRedirectScheme: String = dartDefines["ENTRA_REDIRECT_URI"]
    ?.substringBefore("://")
    ?.trim()
    ?.lowercase()
    ?.takeIf { it.isNotEmpty() }
    ?: "dev.chelomama.yuzuy"

val keystoreProperties = Properties().apply {
    val file = rootProject.file("key.properties")
    if (file.exists()) {
        FileInputStream(file).use { load(it) }
    }
}

fun signingValue(propertyName: String, envName: String): String? =
    keystoreProperties.getProperty(propertyName)?.takeIf { it.isNotBlank() }
        ?: System.getenv(envName)?.takeIf { it.isNotBlank() }

val releaseStoreFile = signingValue("storeFile", "YUZUY_UPLOAD_STORE_FILE")
val releaseStorePassword = signingValue("storePassword", "YUZUY_UPLOAD_STORE_PASSWORD")
val releaseKeyAlias = signingValue("keyAlias", "YUZUY_UPLOAD_KEY_ALIAS")
val releaseKeyPassword = signingValue("keyPassword", "YUZUY_UPLOAD_KEY_PASSWORD")
val hasReleaseSigning = listOf(
    releaseStoreFile,
    releaseStorePassword,
    releaseKeyAlias,
    releaseKeyPassword,
).all { it != null }

android {
    namespace = "dev.chelomama.yuzuy"
    compileSdk = flutter.compileSdkVersion
    ndkVersion = flutter.ndkVersion

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }

    defaultConfig {
        applicationId = "dev.chelomama.yuzuy"
        // flutter_appauth requires API 24+.
        minSdk = maxOf(flutter.minSdkVersion, 24)
        targetSdk = flutter.targetSdkVersion
        versionCode = flutter.versionCode
        versionName = flutter.versionName
        manifestPlaceholders["appAuthRedirectScheme"] = appAuthRedirectScheme
    }

    signingConfigs {
        if (hasReleaseSigning) {
            create("release") {
                storeFile = rootProject.file(releaseStoreFile!!)
                storePassword = releaseStorePassword
                keyAlias = releaseKeyAlias
                keyPassword = releaseKeyPassword
            }
        }
    }

    buildTypes {
        release {
            signingConfig = if (hasReleaseSigning) {
                signingConfigs.getByName("release")
            } else {
                // Fallback for local `flutter run --release`; Play Store rejects debug-signed bundles.
                signingConfigs.getByName("debug")
            }
        }
    }
}

kotlin {
    compilerOptions {
        jvmTarget = org.jetbrains.kotlin.gradle.dsl.JvmTarget.JVM_17
    }
}

flutter {
    source = "../.."
}
