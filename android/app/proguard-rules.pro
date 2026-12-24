# Flutter & Gson/Reflective Plugin keep rules for R8 release builds
-keepattributes *Annotation*
-keep class com.google.android.gms.** { *; }
-dontwarn com.google.android.gms.**
-keep class io.flutter.plugins.** { *; }
-keep class androidx.biometric.** { *; }
-keep class com.google.mlkit.** { *; }
-dontwarn com.google.mlkit.**
