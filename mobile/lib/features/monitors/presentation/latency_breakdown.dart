import 'dart:math';

import 'package:material_ui/material_ui.dart';
import 'package:yuzuy/app/theme.dart';
import 'package:yuzuy/core/utils/formatters.dart';
import 'package:yuzuy/features/monitors/data/monitor_models.dart';

/// Phase timings of one check, each drawn relative to the total.
class LatencyBreakdown extends StatelessWidget {
  const LatencyBreakdown({required this.check, super.key});

  final CheckResult check;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final scheme = theme.colorScheme;
    final phases = [
      ('DNS', check.dnsMs),
      ('TCP', check.tcpMs),
      ('TLS', check.tlsMs),
      ('TTFB', check.ttfbMs),
      ('Total', check.totalMs),
    ];
    final scale = phases.map((p) => p.$2 ?? 0).fold(1, max);
    final textScaler = MediaQuery.textScalerOf(context);
    final number = AppTheme.mono(theme.textTheme.bodyMedium);

    return Column(
      children: [
        for (final (label, ms) in phases)
          MergeSemantics(
            child: Padding(
              padding: const EdgeInsets.symmetric(vertical: 4),
              child: Row(
                children: [
                  SizedBox(
                    width: textScaler.scale(48),
                    child: Text(label, style: theme.textTheme.labelLarge),
                  ),
                  const SizedBox(width: 8),
                  // The label and the value already say what the bar shows.
                  Expanded(
                    child: ExcludeSemantics(
                      child: ClipRRect(
                        borderRadius: BorderRadius.circular(3),
                        child: LinearProgressIndicator(
                          value: (ms ?? 0) / scale,
                          minHeight: 8,
                          color: label == 'Total'
                              ? scheme.onSurface
                              : scheme.onSurfaceVariant,
                          backgroundColor: scheme.surfaceContainerHighest,
                        ),
                      ),
                    ),
                  ),
                  const SizedBox(width: 8),
                  SizedBox(
                    width: textScaler.scale(64),
                    child: Text(
                      formatMs(ms),
                      textAlign: TextAlign.end,
                      style: number,
                    ),
                  ),
                ],
              ),
            ),
          ),
      ],
    );
  }
}
