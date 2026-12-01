import 'package:material_ui/material_ui.dart';
import 'package:yuzuy/app/theme.dart';
import 'package:yuzuy/core/local_checker/local_check_runner.dart';
import 'package:yuzuy/core/utils/formatters.dart';
import 'package:yuzuy/core/widgets/status_badge.dart';
import 'package:yuzuy/features/monitors/data/monitor_models.dart';
import 'package:yuzuy/features/monitors/presentation/assertion_labels.dart';

/// Displays the result of a local ("Probar desde mi dispositivo") check.
Future<void> showLocalCheckResultSheet(
  BuildContext context, {
  required MonitorDetail monitor,
  required LocalCheckResult result,
}) => showModalBottomSheet<void>(
  context: context,
  isScrollControlled: true,
  useSafeArea: true,
  builder: (context) => _LocalCheckResultSheet(
    monitor: monitor,
    result: result,
  ),
);

class _LocalCheckResultSheet extends StatelessWidget {
  const _LocalCheckResultSheet({required this.monitor, required this.result});

  final MonitorDetail monitor;
  final LocalCheckResult result;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final scheme = theme.colorScheme;
    final colors = StatusColors.from(context);
    final hasSecrets = monitor.headerNames.isNotEmpty || monitor.hasBody;
    final code = result.httpStatusCode;

    return Padding(
      padding: const EdgeInsets.fromLTRB(20, 16, 20, 24),
      child: SingleChildScrollView(
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.stretch,
          spacing: 12,
          children: [
            Row(
              children: [
                Expanded(
                  child: Text(
                    'Resultado desde tu dispositivo',
                    style: theme.textTheme.titleMedium,
                  ),
                ),
                StatusBadge(result.status),
              ],
            ),
            Text(
              '${code == null ? 'Sin respuesta HTTP' : 'HTTP $code'} · '
              '${formatMs(result.totalMs)}',
              style: AppTheme.mono(theme.textTheme.titleSmall),
            ),
            if (result.errorSummary case final summary?)
              Text(
                summary,
                style: theme.textTheme.bodyMedium?.copyWith(
                  color: colors.of(result.status).text,
                ),
              ),
            if (hasSecrets)
              DecoratedBox(
                decoration: BoxDecoration(
                  color: scheme.surfaceContainerHighest,
                  borderRadius: BorderRadius.circular(10),
                ),
                child: Padding(
                  padding: const EdgeInsets.all(12),
                  child: Row(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Icon(
                        Icons.lock_outline,
                        size: 18,
                        color: scheme.onSurfaceVariant,
                      ),
                      const SizedBox(width: 8),
                      Expanded(
                        child: Text(
                          'Este monitor tiene cabeceras o cuerpo cifrados en '
                          'el servidor que no se guardan en el dispositivo; '
                          'la prueba local se ejecutó sin ellos.',
                          style: theme.textTheme.bodySmall?.copyWith(
                            color: scheme.onSurfaceVariant,
                          ),
                        ),
                      ),
                    ],
                  ),
                ),
              ),
            if (result.assertions.isNotEmpty) ...[
              Text('Aserciones', style: theme.textTheme.titleSmall),
              for (final outcome in result.assertions)
                Row(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Icon(
                      outcome.skipped
                          ? Icons.info_outline
                          : outcome.passed
                          ? Icons.check_circle_outline
                          : outcome.assertion.severity == AssertionSeverity.down
                          ? Icons.cancel_outlined
                          : Icons.warning_amber_rounded,
                      size: 18,
                      color: outcome.skipped
                          ? scheme.onSurfaceVariant
                          : outcome.passed
                          ? colors.up.text
                          : outcome.assertion.severity == AssertionSeverity.down
                          ? colors.down.text
                          : colors.degraded.text,
                    ),
                    const SizedBox(width: 8),
                    Expanded(
                      child: Column(
                        crossAxisAlignment: CrossAxisAlignment.start,
                        children: [
                          Text(
                            describeAssertion(outcome.assertion),
                            style: theme.textTheme.bodyMedium,
                          ),
                          Text(
                            outcome.message,
                            style: theme.textTheme.bodySmall?.copyWith(
                              color: scheme.onSurfaceVariant,
                            ),
                          ),
                        ],
                      ),
                    ),
                  ],
                ),
            ],
            const SizedBox(height: 4),
            FilledButton(
              onPressed: () => Navigator.of(context).pop(),
              child: const Text('Cerrar'),
            ),
          ],
        ),
      ),
    );
  }
}
