import 'dart:math';

import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/app/theme.dart';
import 'package:yuzuy/core/models/monitor_status.dart';

double contrast(Color a, Color b) {
  final first = a.computeLuminance();
  final second = b.computeLuminance();
  return (max(first, second) + 0.05) / (min(first, second) + 0.05);
}

void main() {
  for (final theme in [AppTheme.light(), AppTheme.dark()]) {
    group('${theme.brightness.name} theme', () {
      final status = theme.extension<StatusColors>()!;
      final scheme = theme.colorScheme;

      test('every status is readable on its container and the surface', () {
        for (final value in MonitorStatus.values) {
          final tone = status.of(value);
          expect(
            contrast(tone.onContainer, tone.container),
            greaterThanOrEqualTo(4.5),
            reason: '$value on container',
          );
          expect(
            contrast(tone.text, scheme.surface),
            greaterThanOrEqualTo(4.5),
            reason: '$value text on surface',
          );
          expect(
            contrast(tone.solid, scheme.surface),
            greaterThanOrEqualTo(2.5),
            reason: '$value bar on surface',
          );
        }
      });

      test('the yuzu accent keeps its actions readable', () {
        expect(scheme.primaryContainer, AppTheme.yuzu);
        expect(
          contrast(scheme.onPrimaryContainer, scheme.primaryContainer),
          greaterThanOrEqualTo(7),
        );
        expect(
          contrast(scheme.onPrimary, scheme.primary),
          greaterThanOrEqualTo(4.5),
        );
        expect(
          contrast(scheme.primary, scheme.surface),
          greaterThanOrEqualTo(4.5),
        );
      });
    });
  }
}
