import 'package:flutter/material.dart';
import 'package:google_fonts/google_fonts.dart';

class AppTheme {
  // === GLASSY DASHBOARD V4 PALETTE ===
  // Signature Obsidian & Solar Gold
  static const Color obsidian = Color(0xFF1E1D1B);
  static const Color obsidianSoft = Color(0xFF2C2A27);
  static const Color solarGold = Color(0xFFF5D042);
  static const Color solarGoldDeep = Color(0xFFC89B14);
  static const Color solarGoldSoft = Color(0xFFFEF4C2);

  // Spatial Warm Architectural Canvas & Frosted Surfaces
  static const Color warmCanvas = Color(0xFFE4D9C8);
  static const Color warmSurface = Color(0xFFF6F1E9);
  static const Color milkyGlass = Color(0xDBFCF9F4);
  static const Color frostedGlassTop = Color(0xBAFAF6F0);
  static const Color frostedGlassBottom = Color(0x82EBE1D4);
  static const Color glassBorder = Color(0xD8FFFFFF);
  static const Color glassBorderSubtle = Color(0x80FFFFFF);
  static const Color warmDivider = Color(0x22262019);

  // Backward-compatible semantic aliases mapped to Glassy V4
  static const Color primary = obsidian;
  static const Color primaryDark = Color(0xFF141311);
  static const Color primaryLight = Color(0xFFF2ECE2);
  static const Color secondary = solarGoldDeep;
  static const Color accent = solarGold;

  // Functional Status Colors (Soft Spatial Tints)
  static const Color success = Color(0xFF16793D);
  static const Color successLight = Color(0xFFD9F3DF);

  static const Color warning = Color(0xFFA15C07);
  static const Color warningLight = Color(0xFFFEF0C7);

  static const Color error = Color(0xFFB91C1C);
  static const Color errorLight = Color(0xFFFDE2E0);

  // Neutral Background & Surface Colors
  static const Color background = warmCanvas;
  static const Color surface = warmSurface;
  static const Color surfaceVariant = Color(0xFFEDE5DA);
  static const Color border = Color(0xFFD8CEC0);
  static const Color borderSubtle = Color(0xFFE8DFD3);

  // Editorial Warm Charcoal Typography Colors
  static const Color textPrimary = Color(0xFF1E1D1B);
  static const Color textSecondary = Color(0xFF696157);
  static const Color textTertiary = Color(0xFF948A7E);
  static const Color textOnDark = Color(0xFFFAF8F5);
  static const Color textOnDarkMuted = Color(0xFFA69E93);

  // Gradients
  static const LinearGradient primaryGradient = LinearGradient(
    colors: [Color(0xFF282623), Color(0xFF171614)],
    begin: Alignment.topLeft,
    end: Alignment.bottomRight,
  );

  static const LinearGradient goldGradient = LinearGradient(
    colors: [Color(0xFFF9DC5C), Color(0xFFEAB308)],
    begin: Alignment.topLeft,
    end: Alignment.bottomRight,
  );

  static const LinearGradient successGradient = LinearGradient(
    colors: [Color(0xFF229A54), Color(0xFF15733B)],
    begin: Alignment.topLeft,
    end: Alignment.bottomRight,
  );

  static const LinearGradient warmGradient = LinearGradient(
    colors: [Color(0xFFF5D042), Color(0xFFD99B16)],
    begin: Alignment.topLeft,
    end: Alignment.bottomRight,
  );

  // Spatial Glass Shadows
  static List<BoxShadow> cardShadow = [
    BoxShadow(
      color: const Color(0xFF2C2217).withValues(alpha: 0.08),
      blurRadius: 24,
      offset: const Offset(0, 10),
    ),
    BoxShadow(
      color: Colors.white.withValues(alpha: 0.35),
      blurRadius: 1,
      offset: const Offset(0, -0.5),
    ),
  ];

  static List<BoxShadow> darkCardShadow = [
    BoxShadow(
      color: const Color(0xFF14110D).withValues(alpha: 0.28),
      blurRadius: 26,
      offset: const Offset(0, 12),
    ),
  ];

  static List<BoxShadow> glowShadow(Color color) => [
    BoxShadow(
      color: color.withValues(alpha: 0.28),
      blurRadius: 18,
      offset: const Offset(0, 7),
    ),
  ];

  static ThemeData get lightTheme {
    final baseTextTheme = GoogleFonts.beVietnamProTextTheme();

    return ThemeData(
      useMaterial3: true,
      brightness: Brightness.light,
      primaryColor: obsidian,
      scaffoldBackgroundColor: Colors.transparent,
      colorScheme: const ColorScheme.light(
        primary: obsidian,
        onPrimary: textOnDark,
        primaryContainer: solarGoldSoft,
        onPrimaryContainer: obsidian,
        secondary: solarGold,
        onSecondary: obsidian,
        surface: warmSurface,
        surfaceContainerHighest: surfaceVariant,
        outline: border,
        error: error,
      ),
      textTheme: baseTextTheme.copyWith(
        headlineLarge: baseTextTheme.headlineLarge?.copyWith(
          fontWeight: FontWeight.w700,
          color: textPrimary,
          letterSpacing: -0.8,
        ),
        headlineMedium: baseTextTheme.headlineMedium?.copyWith(
          fontWeight: FontWeight.w700,
          color: textPrimary,
          letterSpacing: -0.5,
        ),
        titleLarge: baseTextTheme.titleLarge?.copyWith(
          fontWeight: FontWeight.w700,
          color: textPrimary,
          letterSpacing: -0.3,
        ),
        titleMedium: baseTextTheme.titleMedium?.copyWith(
          fontWeight: FontWeight.w600,
          color: textPrimary,
        ),
        titleSmall: baseTextTheme.titleSmall?.copyWith(
          fontWeight: FontWeight.w600,
          color: textSecondary,
        ),
        bodyLarge: baseTextTheme.bodyLarge?.copyWith(
          color: textPrimary,
          fontSize: 15,
        ),
        bodyMedium: baseTextTheme.bodyMedium?.copyWith(
          color: textSecondary,
          fontSize: 13.5,
        ),
        bodySmall: baseTextTheme.bodySmall?.copyWith(
          color: textTertiary,
          fontSize: 12,
        ),
      ),
      appBarTheme: AppBarTheme(
        backgroundColor: Colors.transparent,
        foregroundColor: textPrimary,
        surfaceTintColor: Colors.transparent,
        elevation: 0,
        scrolledUnderElevation: 0,
        centerTitle: false,
        titleTextStyle: GoogleFonts.beVietnamPro(
          fontSize: 18,
          fontWeight: FontWeight.w700,
          color: textPrimary,
          letterSpacing: -0.3,
        ),
        iconTheme: const IconThemeData(color: textPrimary),
      ),
      cardTheme: CardThemeData(
        color: milkyGlass,
        elevation: 0,
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(22),
          side: const BorderSide(color: glassBorder, width: 1),
        ),
        margin: EdgeInsets.zero,
      ),
      dialogTheme: DialogThemeData(
        backgroundColor: const Color(0xFFF7F2EA),
        surfaceTintColor: Colors.transparent,
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.circular(26),
          side: const BorderSide(color: Colors.white, width: 1.2),
        ),
        titleTextStyle: GoogleFonts.beVietnamPro(
          fontSize: 18,
          fontWeight: FontWeight.w700,
          color: textPrimary,
        ),
        contentTextStyle: GoogleFonts.beVietnamPro(
          fontSize: 14,
          color: textSecondary,
          height: 1.45,
        ),
      ),
      bottomSheetTheme: const BottomSheetThemeData(
        backgroundColor: Color(0xFFF7F2EA),
        surfaceTintColor: Colors.transparent,
        shape: RoundedRectangleBorder(
          borderRadius: BorderRadius.vertical(top: Radius.circular(28)),
        ),
      ),
      snackBarTheme: SnackBarThemeData(
        backgroundColor: obsidian,
        contentTextStyle: GoogleFonts.beVietnamPro(
          color: textOnDark,
          fontSize: 13.5,
          fontWeight: FontWeight.w500,
        ),
        behavior: SnackBarBehavior.floating,
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(16)),
      ),
      inputDecorationTheme: InputDecorationTheme(
        filled: true,
        fillColor: const Color(0xDBFCF9F4),
        contentPadding: const EdgeInsets.symmetric(horizontal: 16, vertical: 14),
        hintStyle: GoogleFonts.beVietnamPro(color: textTertiary, fontSize: 13.5),
        labelStyle: GoogleFonts.beVietnamPro(color: textSecondary, fontSize: 13.5),
        prefixIconColor: textSecondary,
        suffixIconColor: textSecondary,
        border: OutlineInputBorder(
          borderRadius: BorderRadius.circular(16),
          borderSide: const BorderSide(color: Colors.white, width: 1),
        ),
        enabledBorder: OutlineInputBorder(
          borderRadius: BorderRadius.circular(16),
          borderSide: const BorderSide(color: Colors.white, width: 1.1),
        ),
        focusedBorder: OutlineInputBorder(
          borderRadius: BorderRadius.circular(16),
          borderSide: const BorderSide(color: obsidian, width: 1.5),
        ),
        errorBorder: OutlineInputBorder(
          borderRadius: BorderRadius.circular(16),
          borderSide: const BorderSide(color: error, width: 1.3),
        ),
        focusedErrorBorder: OutlineInputBorder(
          borderRadius: BorderRadius.circular(16),
          borderSide: const BorderSide(color: error, width: 1.5),
        ),
      ),
      elevatedButtonTheme: ElevatedButtonThemeData(
        style: ElevatedButton.styleFrom(
          backgroundColor: obsidian,
          foregroundColor: textOnDark,
          elevation: 0,
          padding: const EdgeInsets.symmetric(horizontal: 22, vertical: 14),
          shape: const StadiumBorder(),
          textStyle: GoogleFonts.beVietnamPro(
            fontSize: 14.5,
            fontWeight: FontWeight.w600,
          ),
        ),
      ),
      filledButtonTheme: FilledButtonThemeData(
        style: FilledButton.styleFrom(
          backgroundColor: obsidian,
          foregroundColor: textOnDark,
          padding: const EdgeInsets.symmetric(horizontal: 22, vertical: 14),
          shape: const StadiumBorder(),
          textStyle: GoogleFonts.beVietnamPro(
            fontSize: 15,
            fontWeight: FontWeight.w600,
          ),
        ),
      ),
      outlinedButtonTheme: OutlinedButtonThemeData(
        style: OutlinedButton.styleFrom(
          foregroundColor: textPrimary,
          backgroundColor: const Color(0xB8FAF6F0),
          padding: const EdgeInsets.symmetric(horizontal: 18, vertical: 13),
          side: const BorderSide(color: Colors.white, width: 1.2),
          shape: const StadiumBorder(),
          textStyle: GoogleFonts.beVietnamPro(
            fontSize: 14,
            fontWeight: FontWeight.w600,
          ),
        ),
      ),
      textButtonTheme: TextButtonThemeData(
        style: TextButton.styleFrom(
          foregroundColor: obsidian,
          shape: const StadiumBorder(),
          textStyle: GoogleFonts.beVietnamPro(
            fontSize: 13.5,
            fontWeight: FontWeight.w600,
          ),
        ),
      ),
      floatingActionButtonTheme: const FloatingActionButtonThemeData(
        backgroundColor: obsidian,
        foregroundColor: textOnDark,
        elevation: 6,
        shape: StadiumBorder(),
      ),
      dividerTheme: const DividerThemeData(
        color: warmDivider,
        thickness: 1,
        space: 1,
      ),
      progressIndicatorTheme: const ProgressIndicatorThemeData(
        color: obsidian,
        circularTrackColor: Color(0x44FFFFFF),
      ),
    );
  }
}
