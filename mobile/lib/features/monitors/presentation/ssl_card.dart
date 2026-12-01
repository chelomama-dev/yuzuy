import 'package:material_ui/material_ui.dart';
import 'package:yuzuy/app/theme.dart';
import 'package:yuzuy/core/utils/formatters.dart';
import 'package:yuzuy/features/monitors/data/monitor_models.dart';

/// Certificate expiry, colored by the 14 / 7 / 1 day alert thresholds.
class SslCard extends StatelessWidget {
  const SslCard({required this.monitor, super.key});

  final MonitorDetail monitor;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final colors = StatusColors.from(context);
    final days = monitor.sslDaysRemaining;
    final expiresAt = monitor.sslExpiresAt;

    final tone = switch (days) {
      null => colors.paused,
      <= 7 => colors.down,
      <= 14 => colors.degraded,
      _ => colors.up,
    };
    final title = switch (days) {
      null when monitor.url.startsWith('http://') =>
        'Sin certificado: la URL usa HTTP',
      null => 'Aún sin datos del certificado',
      < 0 => 'Certificado caducado',
      0 => 'Caduca hoy',
      1 => 'Caduca en 1 día',
      _ => 'Caduca en $days días',
    };
    final advice = switch (days) {
      null => null,
      <= 1 => 'Renuévalo ya.',
      <= 14 => 'Renuévalo pronto.',
      _ => null,
    };

    return Card(
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Icon(
              days != null && days <= 14 ? Icons.gpp_maybe : Icons.lock,
              color: tone.text,
            ),
            const SizedBox(width: 12),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                spacing: 4,
                children: [
                  Text(
                    title,
                    style: theme.textTheme.titleMedium?.copyWith(
                      color: tone.text,
                    ),
                  ),
                  if (advice != null) Text(advice),
                  if (expiresAt != null)
                    Text('Expira el ${formatDate(expiresAt)}'),
                  if (monitor.sslIssuer case final issuer?)
                    Text(
                      issuer,
                      style: AppTheme.mono(theme.textTheme.bodySmall)
                          .copyWith(color: theme.colorScheme.onSurfaceVariant),
                    ),
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }
}
