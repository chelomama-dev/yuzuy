import 'dart:math';

import 'package:material_ui/material_ui.dart';
import 'package:yuzuy/app/theme.dart';
import 'package:yuzuy/core/models/monitor_status.dart';
import 'package:yuzuy/core/utils/formatters.dart';
import 'package:yuzuy/features/monitors/data/monitor_models.dart';
import 'package:yuzuy/l10n/l10n.dart';

/// One column per check, oldest on the left. Height is total latency and color
/// is status. Tap or drag to inspect a check.
class CheckHistoryBar extends StatelessWidget {
  const CheckHistoryBar({
    required this.checks,
    required this.selected,
    required this.onSelected,
    super.key,
  });

  /// Oldest first, not empty.
  final List<CheckResult> checks;
  final int selected;
  final ValueChanged<int> onSelected;

  static const _height = 64.0;
  static const _barHeight = _height - 8;

  @override
  Widget build(BuildContext context) {
    final colors = StatusColors.from(context);
    final scheme = Theme.of(context).colorScheme;
    final slowest = checks.map((c) => c.totalMs).fold(1, max);
    final failures = checks.where((c) => c.status != MonitorStatus.up).length;

    String describe(int index) {
      final check = checks[index];
      return '${formatDateTime(context.l10n, check.executedAt)}, '
          '${formatMs(check.totalMs)}';
    }

    return LayoutBuilder(
      builder: (context, constraints) {
        void pick(Offset position) {
          final index = (position.dx / constraints.maxWidth * checks.length)
              .floor();
          onSelected(index.clamp(0, checks.length - 1));
        }

        return Semantics(
          label: context.l10n.checkHistorySemantics(checks.length, failures),
          value: describe(selected),
          increasedValue: describe(min(selected + 1, checks.length - 1)),
          decreasedValue: describe(max(selected - 1, 0)),
          textDirection: TextDirection.ltr,
          onIncrease: () => onSelected(min(selected + 1, checks.length - 1)),
          onDecrease: () => onSelected(max(selected - 1, 0)),
          excludeSemantics: true,
          child: GestureDetector(
            behavior: HitTestBehavior.opaque,
            onTapDown: (details) => pick(details.localPosition),
            onHorizontalDragUpdate: (details) => pick(details.localPosition),
            child: SizedBox(
              height: _height,
              child: Row(
                crossAxisAlignment: CrossAxisAlignment.end,
                children: [
                  for (final (index, check) in checks.indexed)
                    Expanded(
                      child: Column(
                        mainAxisAlignment: MainAxisAlignment.end,
                        children: [
                          FractionallySizedBox(
                            widthFactor: 0.7,
                            child: Container(
                              height: max(
                                8,
                                _barHeight * check.totalMs / slowest,
                              ),
                              decoration: BoxDecoration(
                                color: colors.of(check.status).solid,
                                borderRadius: BorderRadius.circular(2),
                              ),
                            ),
                          ),
                          const SizedBox(height: 4),
                          // Marks the inspected check, whatever its height.
                          Container(
                            height: 4,
                            color: index == selected
                                ? scheme.onSurface
                                : Colors.transparent,
                          ),
                        ],
                      ),
                    ),
                ],
              ),
            ),
          ),
        );
      },
    );
  }
}
