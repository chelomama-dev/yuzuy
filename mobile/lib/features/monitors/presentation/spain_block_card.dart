import 'package:material_ui/material_ui.dart';
import 'package:yuzuy/app/theme.dart';
import 'package:yuzuy/l10n/l10n.dart';

/// Explains why a monitor that works may not load for visitors in Spain.
class SpainBlockCard extends StatelessWidget {
  const SpainBlockCard({required this.operators, super.key});

  final List<String> operators;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final tone = StatusColors.from(context).degraded;
    final l10n = context.l10n;

    return Card(
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Icon(Icons.public_off, color: tone.text),
            const SizedBox(width: 12),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                spacing: 4,
                children: [
                  Text(
                    l10n.blockedInSpainBy(operators.join(', ')),
                    style: theme.textTheme.titleMedium?.copyWith(
                      color: tone.text,
                    ),
                  ),
                  Text(l10n.blockedInSpainBody),
                  Text(
                    l10n.blockedInSpainSource,
                    style: theme.textTheme.bodySmall?.copyWith(
                      color: theme.colorScheme.onSurfaceVariant,
                    ),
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
