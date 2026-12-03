import 'package:flutter/material.dart';

class AppTheme {
  // === SPATIAL WARM LUXE 60FPS PALETTE (Synced with KhoXR Web Portal) ===
  // Signature Obsidian & Warm Amber Gold
  static const Color obsidian = Color(0xFF141413);
  static const Color obsidianSoft = Color(0xFF282623);
  static const Color solarGold = Color(0xFFF5D042);
  static const Color solarGoldDeep = Color(0xFFD97706);
  static const Color solarGoldSoft = Color(0xFFFEF3C7);
  static const Color amberAccent = Color(0xFFD97706);
  static const Color amberSoft = Color(0xFFFEF3C7);

  // Spatial Warm Architectural Canvas & Translucent Luxe Surfaces
  static const Color warmCanvas = Color(0xFFF5F2EB);
  static const Color warmSurface = Color(0xFFFAF8F4);
  static const Color milkyGlass = Color(0xF7FFFFFF);
  static const Color frostedGlassTop = Color(0xFFFFFFFF);
  static const Color frostedGlassBottom = Color(0xFFF7F2EA);
  static const Color glassBorder = Color(0x141C1917);
  static const Color glassBorderSubtle = Color(0x99FFFFFF);
  static const Color warmDivider = Color(0x141C1917);

  // Backward-compatible semantic aliases
  static const Color primary = obsidian;
  static const Color primaryDark = Color(0xFF0E0E0D);
  static const Color primaryLight = Color(0xFFF5EFE6);
  static const Color secondary = solarGoldDeep;
  static const Color accent = solarGold;

  // Functional Status Colors (Soft Spatial Tints)
  static const Color emerald = Color(0xFF047857);
  static const Color emeraldLight = Color(0xFFD1FAE5);
  static const Color info = Color(0xFF1D4ED8);
  static const Color infoLight = Color(0xFFDBEAFE);

  static const Color success = Color(0xFF15803D);
  static const Color successLight = Color(0xFFDCFCE7);

  static const Color warning = Color(0xFFB45309);
  static const Color warningLight = Color(0xFFFEF3C7);

  static const Color error = Color(0xFFB91C1C);
  static const Color errorLight = Color(0xFFFEE2E2);

  // Neutral Background & Surface Colors
  static const Color background = warmCanvas;
  static const Color surface = warmSurface;
  static const Color surfaceVariant = Color(0xFFEDE8DE);
  static const Color border = Color(0xFFE4DDD1);
  static const Color borderSubtle = Color(0xFFF0EBE2);

  // Editorial Warm Charcoal Typography Colors
  static const Color textPrimary = Color(0xFF141413);
  static const Color textSecondary = Color(0xFF5C564E);
  static const Color textTertiary = Color(0xFF8C8479);
  static const Color textOnDark = Color(0xFFFAF8F5);
  static const Color textOnDarkMuted = Color(0xFFA8A095);

  // Design System Radii & 8pt Grid Tokens
  static const double cardRadius = 16.0;
  static const double sheetRadius = 24.0;
  static const double inputRadius = 12.0;

  static const double spaceXs = 4.0;
  static const double spaceSm = 8.0;
  static const double spaceMd = 16.0;
  static const double spaceLg = 24.0;
  static const double spaceXl = 32.0;

  static const String fontFamily = 'Roboto';
  static const List<FontFeature> tabularFigures = [FontFeature.tabularFigures()];

  static TextStyle numericStyle({
    required double fontSize,
    FontWeight fontWeight = FontWeight.w700,
    Color color = textPrimary,
    double? letterSpacing,
    double? height,
  }) {
    return TextStyle(
      fontFamily: fontFamily,
      fontSize: fontSize,
      fontWeight: fontWeight,
      color: color,
      letterSpacing: letterSpacing,
      height: height,
      fontFeatures: tabularFigures,
    );
  }

  // Gradients
  static const LinearGradient primaryGradient = LinearGradient(
    colors: [Color(0xFF282623), Color(0xFF141413)],
    begin: Alignment.topLeft,
    end: Alignment.bottomRight,
  );

  static const LinearGradient goldGradient = LinearGradient(
    colors: [Color(0xFFF9DC5C), Color(0xFFD97706)],
    begin: Alignment.topLeft,
    end: Alignment.bottomRight,
  );

  static const LinearGradient successGradient = LinearGradient(
    colors: [Color(0xFF059669), Color(0xFF047857)],
    begin: Alignment.topLeft,
    end: Alignment.bottomRight,
  );

  static const LinearGradient warmGradient = LinearGradient(
    colors: [Color(0xFFF5D042), Color(0xFFD97706)],
    begin: Alignment.topLeft,
    end: Alignment.bottomRight,
  );

  // Soft Apple / Material 3 Elevation Shadows (Zero-Lag GPU)
  static List<BoxShadow> cardShadow = [
    BoxShadow(
      color: const Color(0xFF1C1917).withValues(alpha: 0.05),
      blurRadius: 18,
      offset: const Offset(0, 6),
    ),
    BoxShadow(
      color: const Color(0xFF1C1917).withValues(alpha: 0.03),
      blurRadius: 4,
      offset: const Offset(0, 1),
    ),
  ];

  static List<BoxShadow> darkCardShadow = [
    BoxShadow(
      color: const Color(0xFF141413).withValues(alpha: 0.24),
      blurRadius: 22,
      offset: const Offset(0, 10),
    ),
    BoxShadow(
      color: const Color(0xFF141413).withValues(alpha: 0.12),
      blurRadius: 6,
      offset: const Offset(0, 2),
    ),
  ];

  static List<BoxShadow> glowShadow(Color color) => [
    BoxShadow(
      color: color.withValues(alpha: 0.26),
      blurRadius: 16,
      offset: const Offset(0, 6),
    ),
  ];

  static ThemeData get lightTheme {
    final baseTheme = ThemeData(
      useMaterial3: true,
      brightness: Brightness.light,
      fontFamily: fontFamily,
    );
    final baseTextTheme = baseTheme.textTheme;

    return ThemeData(
      useMaterial3: true,
      brightness: Brightness.light,
      fontFamily: fontFamily,
      primaryColor: obsidian,
      scaffoldBackgroundColor: Colors.transparent,
      colorScheme: const ColorScheme.light(
        primary: obsidian,
        onPrimary: textOnDark,
        primaryContainer: amberSoft,
        onPrimaryContainer: obsidian,
        secondary: amberAccent,
        onSecondary: Colors.white,
        surface: warmSurface,
        surfaceContainerHighest: surfaceVariant,
        outline: border,
        error: error,
      ),
      textTheme: baseTextTheme.copyWith(
        headlineLarge: baseTextTheme.headlineLarge?.copyWith(
          fontFamily: fontFamily,
          fontWeight: FontWeight.w700,
          color: textPrimary,
          letterSpacing: -0.7,
        ),
        headlineMedium: baseTextTheme.headlineMedium?.copyWith(
          fontFamily: fontFamily,
          fontWeight: FontWeight.w700,
          color: textPrimary,
          letterSpacing: -0.4,
        ),
        titleLarge: baseTextTheme.titleLarge?.copyWith(
          fontFamily: fontFamily,
          fontWeight: FontWeight.w700,
          color: textPrimary,
          letterSpacing: -0.25,
        ),
        titleMedium: baseTextTheme.titleMedium?.copyWith(
          fontFamily: fontFamily,
          fontWeight: FontWeight.w600,
          color: textPrimary,
        ),
        titleSmall: baseTextTheme.titleSmall?.copyWith(
          fontFamily: fontFamily,
          fontWeight: FontWeight.w600,
          color: textSecondary,
        ),
        bodyLarge: baseTextTheme.bodyLarge?.copyWith(
          fontFamily: fontFamily,
          color: textPrimary,
          fontSize: 15,
        ),
        bodyMedium: baseTextTheme.bodyMedium?.copyWith(
          fontFamily: fontFamily,
          color: textSecondary,
          fontSize: 13.5,
        ),
        bodySmall: baseTextTheme.bodySmall?.copyWith(
          fontFamily: fontFamily,
          color: textTertiary,
          fontSize: 12,
        ),
      ),
      appBarTheme: const AppBarTheme(
        backgroundColor: Colors.transparent,
        foregroundColor: textPrimary,
        surfaceTintColor: Colors.transparent,
        elevation: 0,
        scrolledUnderElevation: 0,
        centerTitle: false,
        titleTextStyle: TextStyle(
          fontFamily: fontFamily,
          fontSize: 18,
          fontWeight: FontWeight.w700,
          color: textPrimary,
          letterSpacing: -0.3,
        ),
        iconTheme: IconThemeData(color: textPrimary),
      ),
      cardTheme: CardThemeData(
        color: milkyGlass,
        elevation: 0,
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(cardRadius),
          side: const BorderSide(color: border, width: 1),
        ),
        margin: EdgeInsets.zero,
      ),
      dialogTheme: DialogThemeData(
        backgroundColor: warmSurface,
        surfaceTintColor: Colors.transparent,
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(sheetRadius),
          side: const BorderSide(color: Colors.white, width: 1),
        ),
        titleTextStyle: const TextStyle(
          fontFamily: fontFamily,
          fontSize: 18,
          fontWeight: FontWeight.w700,
          color: textPrimary,
        ),
        contentTextStyle: const TextStyle(
          fontFamily: fontFamily,
          fontSize: 14,
          color: textSecondary,
          height: 1.45,
        ),
      ),
      bottomSheetTheme: const BottomSheetThemeData(
        backgroundColor: warmSurface,
        surfaceTintColor: Colors.transparent,
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.vertical(top: Radius.circular(sheetRadius)),
        ),
      ),
      snackBarTheme: SnackBarThemeData(
        backgroundColor: obsidian,
        contentTextStyle: const TextStyle(
          fontFamily: fontFamily,
          color: textOnDark,
          fontSize: 13.5,
          fontWeight: FontWeight.w500,
        ),
        behavior: SnackBarBehavior.floating,
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(inputRadius),
        ),
      ),
      inputDecorationTheme: InputDecorationTheme(
        filled: true,
        fillColor: Colors.white.withValues(alpha: 0.94),
        contentPadding: const EdgeInsets.symmetric(horizontal: 16, vertical: 14),
        hintStyle: const TextStyle(
          fontFamily: fontFamily,
          color: textTertiary,
          fontSize: 13.5,
        ),
        labelStyle: const TextStyle(
          fontFamily: fontFamily,
          color: textSecondary,
          fontSize: 13.5,
          fontWeight: FontWeight.w500,
        ),
        floatingLabelStyle: const TextStyle(
          fontFamily: fontFamily,
          color: amberAccent,
          fontSize: 13,
          fontWeight: FontWeight.w600,
        ),
        prefixIconColor: textSecondary,
        suffixIconColor: textSecondary,
        border: OutlineInputBorder(
          borderRadius: BorderRadius.circular(inputRadius),
          borderSide: const BorderSide(color: border, width: 1),
        ),
        enabledBorder: OutlineInputBorder(
          borderRadius: BorderRadius.circular(inputRadius),
          borderSide: const BorderSide(color: border, width: 1),
        ),
        focusedBorder: OutlineInputBorder(
          borderRadius: BorderRadius.circular(inputRadius),
          borderSide: const BorderSide(color: amberAccent, width: 1.6),
        ),
        errorBorder: OutlineInputBorder(
          borderRadius: BorderRadius.circular(inputRadius),
          borderSide: const BorderSide(color: error, width: 1.2),
        ),
        focusedErrorBorder: OutlineInputBorder(
          borderRadius: BorderRadius.circular(inputRadius),
          borderSide: const BorderSide(color: error, width: 1.6),
        ),
      ),
      elevatedButtonTheme: ElevatedButtonThemeData(
        style: ElevatedButton.styleFrom(
          backgroundColor: obsidian,
          foregroundColor: textOnDark,
          elevation: 2,
          shadowColor: obsidian.withValues(alpha: 0.25),
          minimumSize: const Size(0, 44),
          padding: const EdgeInsets.symmetric(horizontal: 20, vertical: 12),
          shape: RoundedRectangleBorder(
            borderRadius: BorderRadius.circular(14),
          ),
          textStyle: const TextStyle(
            fontFamily: fontFamily,
            fontSize: 14.5,
            fontWeight: FontWeight.w600,
          ),
        ),
      ),
      filledButtonTheme: FilledButtonThemeData(
        style: FilledButton.styleFrom(
          backgroundColor: obsidian,
          foregroundColor: textOnDark,
          minimumSize: const Size(0, 44),
          padding: const EdgeInsets.symmetric(horizontal: 20, vertical: 12),
          shape: RoundedRectangleBorder(
            borderRadius: BorderRadius.circular(14),
          ),
          textStyle: const TextStyle(
            fontFamily: fontFamily,
            fontSize: 15,
            fontWeight: FontWeight.w600,
          ),
        ),
      ),
      outlinedButtonTheme: OutlinedButtonThemeData(
        style: OutlinedButton.styleFrom(
          foregroundColor: textPrimary,
          backgroundColor: Colors.white.withValues(alpha: 0.88),
          minimumSize: const Size(0, 40),
          padding: const EdgeInsets.symmetric(horizontal: 16, vertical: 10),
          side: const BorderSide(color: border, width: 1.1),
          shape: RoundedRectangleBorder(
            borderRadius: BorderRadius.circular(14),
          ),
          textStyle: const TextStyle(
            fontFamily: fontFamily,
            fontSize: 14,
            fontWeight: FontWeight.w600,
          ),
        ),
      ),
      textButtonTheme: TextButtonThemeData(
        style: TextButton.styleFrom(
          foregroundColor: obsidian,
          shape: RoundedRectangleBorder(
            borderRadius: BorderRadius.circular(12),
          ),
          textStyle: const TextStyle(
            fontFamily: fontFamily,
            fontSize: 13.5,
            fontWeight: FontWeight.w600,
          ),
        ),
      ),
      floatingActionButtonTheme: FloatingActionButtonThemeData(
        backgroundColor: obsidian,
        foregroundColor: textOnDark,
        elevation: 6,
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(999),
        ),
      ),
      dividerTheme: const DividerThemeData(
        color: warmDivider,
        thickness: 1,
        space: 1,
      ),
      progressIndicatorTheme: const ProgressIndicatorThemeData(
        color: amberAccent,
        circularTrackColor: surfaceVariant,
      ),
    );
  }
}
