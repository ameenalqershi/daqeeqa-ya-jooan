import 'package:flutter/material.dart';

abstract final class DaqColors {
  static const background = Color(0xFFF5F8FA);
  static const ink = Color(0xFF252A30);
  static const primary = Color(0xFF07A9D6);
  static const primaryDark = Color(0xFF00789B);
  static const tint = Color(0xFFE0F7FD);
  static const muted = Color(0xFF647681);
  static const surface = Color(0xFFFFFFFF);
  static const border = Color(0xFFDDE7EC);
}

abstract final class DaqSpace {
  static const double xs = 4, sm = 8, md = 12, lg = 16, xl = 24, xxl = 32;
}
abstract final class DaqRadius {
  static const double control = 12, card = 16, pill = 999;
}
abstract final class DaqElevation {
  static const card = [BoxShadow(color: Color(0x14252A30), blurRadius: 12, offset: Offset(0, 3))];
}

ThemeData daqTheme() {
  final scheme = ColorScheme.fromSeed(seedColor: DaqColors.primary, brightness: Brightness.light)
      .copyWith(primary: DaqColors.primaryDark, onPrimary: DaqColors.surface,
          surface: DaqColors.surface, onSurface: DaqColors.ink, outline: DaqColors.muted);
  return ThemeData(useMaterial3: true, colorScheme: scheme,
    fontFamily: 'packages/daqeeqa_design_system/Cairo', scaffoldBackgroundColor: DaqColors.background,
    filledButtonTheme: FilledButtonThemeData(style: FilledButton.styleFrom(
      minimumSize: const Size(48, 48), shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(DaqRadius.control)))),
    inputDecorationTheme: InputDecorationTheme(filled: true, fillColor: DaqColors.surface,
      border: OutlineInputBorder(borderRadius: BorderRadius.circular(DaqRadius.control))),
  );
}

Duration daqMotion(BuildContext context, {Duration normal = const Duration(milliseconds: 180)}) =>
    MediaQuery.maybeOf(context)?.disableAnimations == true || MediaQuery.maybeOf(context)?.accessibleNavigation == true
        ? Duration.zero : normal;
