import 'package:flutter/material.dart';

class AppSpacing {
  static const double xs = 4;
  static const double sm = 8;
  static const double md = 12;
  static const double lg = 16;
  static const double xl = 24;
  static const double xxl = 32;
}

@immutable
class AppSemanticColors extends ThemeExtension<AppSemanticColors> {
  const AppSemanticColors({
    this.success = const Color(0xFF3F6B2E),
    this.successBg = const Color(0xFFE6EEDC),
    this.warning = const Color(0xFF8A6512),
    this.warningBg = const Color(0xFFF5ECD3),
    this.info = const Color(0xFF2A6CB8),
    this.infoBg = const Color(0xFFE3ECF7),
  });

  final Color success, successBg, warning, warningBg, info, infoBg;

  @override
  AppSemanticColors copyWith() => const AppSemanticColors();

  @override
  AppSemanticColors lerp(ThemeExtension<AppSemanticColors>? other, double t) =>
      this;
}

ThemeData buildAppTheme() {
  const outlineVariant = Color.fromRGBO(31, 30, 29, 0.12);
  final scheme = ColorScheme.fromSeed(seedColor: const Color(0xFFD97757))
      .copyWith(
        primary: const Color(0xFFB85A3A),
        onPrimary: Colors.white,
        primaryContainer: const Color(0xFFE3DACC),
        onPrimaryContainer: const Color(0xFF141413),
        secondary: const Color(0xFFD97757),
        error: const Color(0xFFB23A2B),
        errorContainer: const Color(0xFFF7E1DC),
        onErrorContainer: const Color(0xFFB23A2B),
        surface: const Color(0xFFFAF9F5),
        surfaceContainerLowest: Colors.white,
        surfaceContainer: const Color(0xFFF5F4ED),
        onSurface: const Color(0xFF141413),
        onSurfaceVariant: const Color(0xFF5E5D59),
        outline: const Color(0xFF73726C),
        outlineVariant: outlineVariant,
      );

  final base = ThemeData(
    fontFamily: 'BeVietnamPro',
    useMaterial3: true,
    brightness: Brightness.light,
    colorScheme: scheme,
  );
  final text = base.textTheme.copyWith(
    headlineSmall: base.textTheme.headlineSmall?.copyWith(
      fontFamily: 'SourceSerif4',
      fontVariations: const [FontVariation('wght', 500)],
      fontWeight: FontWeight.w500,
    ),
    displaySmall: base.textTheme.displaySmall?.copyWith(
      fontWeight: FontWeight.w700,
      fontFeatures: const [FontFeature.tabularFigures()],
    ),
  );

  RoundedRectangleBorder shape(double r) =>
      RoundedRectangleBorder(borderRadius: BorderRadius.circular(r));
  OutlineInputBorder border(Color c, [double w = 1]) => OutlineInputBorder(
    borderRadius: BorderRadius.circular(8),
    borderSide: BorderSide(color: c, width: w),
  );

  return base.copyWith(
    textTheme: text,
    scaffoldBackgroundColor: scheme.surface,
    extensions: const [AppSemanticColors()],
    materialTapTargetSize: MaterialTapTargetSize.padded,
    appBarTheme: AppBarTheme(
      backgroundColor: scheme.surface,
      foregroundColor: scheme.onSurface,
      elevation: 0,
      scrolledUnderElevation: 0,
    ),
    cardTheme: CardThemeData(
      color: Colors.white,
      elevation: 0,
      margin: EdgeInsets.zero,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.circular(12),
        side: const BorderSide(color: outlineVariant),
      ),
    ),
    filledButtonTheme: FilledButtonThemeData(
      style: FilledButton.styleFrom(
        minimumSize: const Size(88, 48),
        shape: shape(8),
      ),
    ),
    outlinedButtonTheme: OutlinedButtonThemeData(
      style: OutlinedButton.styleFrom(
        minimumSize: const Size(88, 48),
        shape: shape(8),
      ),
    ),
    inputDecorationTheme: InputDecorationTheme(
      filled: true,
      fillColor: Colors.white,
      floatingLabelBehavior: FloatingLabelBehavior.always,
      hintStyle: TextStyle(color: scheme.onSurfaceVariant),
      border: border(outlineVariant),
      enabledBorder: border(outlineVariant),
      focusedBorder: border(const Color(0xFFD97757), 2),
      errorBorder: border(scheme.error),
    ),
    bottomSheetTheme: const BottomSheetThemeData(
      backgroundColor: Colors.white,
      shape: RoundedRectangleBorder(
        borderRadius: BorderRadius.vertical(top: Radius.circular(16)),
      ),
    ),
    navigationBarTheme: NavigationBarThemeData(
      backgroundColor: scheme.surfaceContainer,
      indicatorColor: scheme.primaryContainer,
    ),
  );
}
