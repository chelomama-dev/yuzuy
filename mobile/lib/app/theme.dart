import 'package:material_ui/material_ui.dart';
import 'package:yuzuy/core/models/monitor_status.dart';

/// Material 3 themes: neutral surfaces, with the yuzu citrus accent reserved
/// for actions and selection.
abstract final class AppTheme {
  static const yuzu = Color(0xFFD9E021);

  static const _onYuzu = Color(0xFF1A1D00);

  static ThemeData light() => _build(
    ColorScheme.fromSeed(
      seedColor: yuzu,
      dynamicSchemeVariant: DynamicSchemeVariant.neutral,
    ).copyWith(
      primary: const Color(0xFF545A00),
      onPrimary: Colors.white,
      primaryContainer: yuzu,
      onPrimaryContainer: _onYuzu,
      secondaryContainer: const Color(0xFFEDF2A6),
      onSecondaryContainer: _onYuzu,
      surface: const Color(0xFFFBFCF8),
    ),
    StatusColors.light,
  );

  static ThemeData dark() => _build(
    ColorScheme.fromSeed(
      seedColor: yuzu,
      brightness: Brightness.dark,
      dynamicSchemeVariant: DynamicSchemeVariant.neutral,
    ).copyWith(
      primary: yuzu,
      onPrimary: _onYuzu,
      primaryContainer: yuzu,
      onPrimaryContainer: _onYuzu,
      secondaryContainer: const Color(0xFF3F430D),
      onSecondaryContainer: const Color(0xFFEDF2A6),
      surface: const Color(0xFF11130E),
    ),
    StatusColors.dark,
  );

  static ThemeData _build(ColorScheme scheme, StatusColors status) {
    const radius = BorderRadius.all(Radius.circular(12));
    return ThemeData(
      colorScheme: scheme,
      scaffoldBackgroundColor: scheme.surface,
      extensions: [status],
      appBarTheme: AppBarTheme(
        backgroundColor: scheme.surface,
        scrolledUnderElevation: 2,
      ),
      cardTheme: CardThemeData(
        elevation: 0,
        margin: EdgeInsets.zero,
        color: scheme.surfaceContainerLow,
        clipBehavior: Clip.antiAlias,
        shape: RoundedRectangleBorder(
          borderRadius: radius,
          side: BorderSide(color: scheme.outlineVariant),
        ),
      ),
      inputDecorationTheme: const InputDecorationThemeData(
        border: OutlineInputBorder(borderRadius: radius),
        isDense: true,
      ),
      filledButtonTheme: FilledButtonThemeData(
        style: FilledButton.styleFrom(
          backgroundColor: scheme.primaryContainer,
          foregroundColor: scheme.onPrimaryContainer,
          minimumSize: const Size(64, 48),
        ),
      ),
      outlinedButtonTheme: OutlinedButtonThemeData(
        style: OutlinedButton.styleFrom(minimumSize: const Size(64, 48)),
      ),
      snackBarTheme: const SnackBarThemeData(
        behavior: SnackBarBehavior.floating,
      ),
    );
  }

  /// For URLs, headers, payloads and measurements.
  static TextStyle mono(TextStyle? base) =>
      (base ?? const TextStyle()).copyWith(
        fontFamily: 'monospace',
        fontFamilyFallback: const ['Menlo', 'Courier'],
        fontFeatures: const [FontFeature.tabularFigures()],
      );
}

/// The colors of one monitor status.
@immutable
class StatusTone {
  const StatusTone({
    required this.solid,
    required this.container,
    required this.onContainer,
    required this.text,
  });

  /// Bars, dots and chart marks.
  final Color solid;
  final Color container;
  final Color onContainer;

  /// Status-colored text on the plain surface.
  final Color text;

  static StatusTone lerp(StatusTone a, StatusTone b, double t) => StatusTone(
    solid: Color.lerp(a.solid, b.solid, t)!,
    container: Color.lerp(a.container, b.container, t)!,
    onContainer: Color.lerp(a.onContainer, b.onContainer, t)!,
    text: Color.lerp(a.text, b.text, t)!,
  );
}

/// Semantic colors: green up, amber degraded, red down, neutral paused.
@immutable
class StatusColors extends ThemeExtension<StatusColors> {
  const StatusColors({
    required this.up,
    required this.degraded,
    required this.down,
    required this.paused,
  });

  final StatusTone up;
  final StatusTone degraded;
  final StatusTone down;
  final StatusTone paused;

  static const light = StatusColors(
    up: StatusTone(
      solid: Color(0xFF1F8F4E),
      container: Color(0xFFD6F2DE),
      onContainer: Color(0xFF0D4F27),
      text: Color(0xFF136B36),
    ),
    degraded: StatusTone(
      solid: Color(0xFFBF7F00),
      container: Color(0xFFFFE5B0),
      onContainer: Color(0xFF583700),
      text: Color(0xFF855400),
    ),
    down: StatusTone(
      solid: Color(0xFFCC2F2A),
      container: Color(0xFFFFDAD6),
      onContainer: Color(0xFF7D1012),
      text: Color(0xFFAC1B1B),
    ),
    paused: StatusTone(
      solid: Color(0xFF7C8074),
      container: Color(0xFFE4E5DC),
      onContainer: Color(0xFF3A3D33),
      text: Color(0xFF55584D),
    ),
  );

  static const dark = StatusColors(
    up: StatusTone(
      solid: Color(0xFF4CC77A),
      container: Color(0xFF0F3B23),
      onContainer: Color(0xFFA8EBC0),
      text: Color(0xFF7FDDA0),
    ),
    degraded: StatusTone(
      solid: Color(0xFFF2B233),
      container: Color(0xFF472F00),
      onContainer: Color(0xFFFFDC99),
      text: Color(0xFFFFCB66),
    ),
    down: StatusTone(
      solid: Color(0xFFFF6B61),
      container: Color(0xFF5E1715),
      onContainer: Color(0xFFFFD2CD),
      text: Color(0xFFFFA89F),
    ),
    paused: StatusTone(
      solid: Color(0xFF8D9185),
      container: Color(0xFF33362D),
      onContainer: Color(0xFFDADCD0),
      text: Color(0xFFBFC2B5),
    ),
  );

  StatusTone of(MonitorStatus status) => switch (status) {
    MonitorStatus.up => up,
    MonitorStatus.degraded => degraded,
    MonitorStatus.down => down,
    MonitorStatus.paused ||
    MonitorStatus.pending ||
    MonitorStatus.unknown => paused,
  };

  static StatusColors from(BuildContext context) =>
      Theme.of(context).extension<StatusColors>()!;

  @override
  StatusColors copyWith({
    StatusTone? up,
    StatusTone? degraded,
    StatusTone? down,
    StatusTone? paused,
  }) => StatusColors(
    up: up ?? this.up,
    degraded: degraded ?? this.degraded,
    down: down ?? this.down,
    paused: paused ?? this.paused,
  );

  @override
  StatusColors lerp(StatusColors? other, double t) {
    if (other == null) return this;
    return StatusColors(
      up: StatusTone.lerp(up, other.up, t),
      degraded: StatusTone.lerp(degraded, other.degraded, t),
      down: StatusTone.lerp(down, other.down, t),
      paused: StatusTone.lerp(paused, other.paused, t),
    );
  }
}
