import java.util.Properties

plugins {
    id("com.android.application")
    id("kotlin-android")
    // The Flutter Gradle Plugin must be applied after the Android and Kotlin Gradle plugins.
    id("dev.flutter.flutter-gradle-plugin")
}

// Khóa ký release: android/key.properties hoặc biến môi trường (CI). Không commit.
val keyProps = Properties().apply {
    val f = rootProject.file("key.properties")
    if (f.exists()) f.inputStream().use { load(it) }
}
fun signProp(name: String, env: String): String? =
    keyProps.getProperty(name) ?: System.getenv(env)

android {
    namespace = "com.grocery.grocery_mobile"
    compileSdk = flutter.compileSdkVersion
    ndkVersion = flutter.ndkVersion

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }

    kotlinOptions {
        jvmTarget = JavaVersion.VERSION_17.toString()
    }

    defaultConfig {
        applicationId = "vn.grocerystore.app"
        minSdk = flutter.minSdkVersion
        targetSdk = flutter.targetSdkVersion
        versionCode = flutter.versionCode
        versionName = flutter.versionName
    }

    signingConfigs {
        create("release") {
            val storePath = signProp("storeFile", "ANDROID_KEYSTORE_FILE")
            if (storePath != null) {
                storeFile = rootProject.file(storePath)
                storePassword = signProp("storePassword", "ANDROID_KEYSTORE_PASSWORD")
                keyAlias = signProp("keyAlias", "ANDROID_KEY_ALIAS")
                keyPassword = signProp("keyPassword", "ANDROID_KEY_PASSWORD")
            }
        }
    }

    buildTypes {
        release {
            signingConfig = signingConfigs.getByName("release")
        }
    }
}

// Chỉ chặn khi build release, tránh ký nhầm bằng khóa debug; debug không cần khóa.
gradle.taskGraph.whenReady {
    val releaseBuild = allTasks.any { it.name.contains("Release") && it.name.startsWith("assemble") || it.name.startsWith("bundle") && it.name.contains("Release") }
    if (releaseBuild && android.signingConfigs.getByName("release").storeFile == null) {
        throw GradleException("Thiếu khóa ký release: tạo android/key.properties hoặc đặt ANDROID_KEYSTORE_FILE (xem android/key.properties.example)")
    }
}

flutter {
    source = "../.."
}
