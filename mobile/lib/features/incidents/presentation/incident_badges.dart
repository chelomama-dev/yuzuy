import 'package:material_ui/material_ui.dart';
import 'package:yuzuy/app/theme.dart';
import 'package:yuzuy/features/incidents/data/incident_models.dart';
import 'package:yuzuy/l10n/l10n.dart';

String incidentSeverityLabel(
  AppLocalizations l10n,
  IncidentSeverity severity,
) => switch (severity) {
  IncidentSeverity.down => l10n.statusDown,
  IncidentSeverity.degraded => l10n.statusDegraded,
};

IconData incidentSeverityIcon(IncidentSeverity severity) => switch (severity) {
  IncidentSeverity.down => Icons.cancel,
  IncidentSeverity.degraded => Icons.warning_rounded,
};

String incidentStatusLabel(AppLocalizations l10n, IncidentStatus status) =>
    switch (status) {
      IncidentStatus.open => l10n.incidentOpen,
      IncidentStatus.resolved => l10n.incidentResolved,
    };

class IncidentSeverityBadge extends StatelessWidget {
  const IncidentSeverityBadge(this.severity, {super.key});

  final IncidentSeverity severity;

  @override
  Widget build(BuildContext context) {
    final colors = StatusColors.from(context);
    final tone = severity == IncidentSeverity.down
        ? colors.down
        : colors.degraded;
    return _PillBadge(
      background: tone.container,
      foreground: tone.onContainer,
      icon: incidentSeverityIcon(severity),
      label: incidentSeverityLabel(context.l10n, severity),
    );
  }
}

class IncidentStatusBadge extends StatelessWidget {
  const IncidentStatusBadge(this.status, {super.key});

  final IncidentStatus status;

  @override
  Widget build(BuildContext context) {
    final colors = StatusColors.from(context);
    final scheme = Theme.of(context).colorScheme;
    final (bg, fg, icon) = switch (status) {
      IncidentStatus.open => (
        scheme.secondaryContainer,
        scheme.onSecondaryContainer,
        Icons.error_outline,
      ),
      IncidentStatus.resolved => (
        colors.up.container,
        colors.up.onContainer,
        Icons.check_circle_outline,
      ),
    };
    return _PillBadge(
      background: bg,
      foreground: fg,
      icon: icon,
      label: incidentStatusLabel(context.l10n, status),
    );
  }
}

class AcknowledgedBadge extends StatelessWidget {
  const AcknowledgedBadge({super.key});

  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    return _PillBadge(
      background: scheme.surfaceContainerHighest,
      foreground: scheme.onSurfaceVariant,
      icon: Icons.verified_user_outlined,
      label: context.l10n.acknowledged,
    );
  }
}

class _PillBadge extends StatelessWidget {
  const _PillBadge({
    required this.background,
    required this.foreground,
    required this.icon,
    required this.label,
  });

  final Color background;
  final Color foreground;
  final IconData icon;
  final String label;

  @override
  Widget build(BuildContext context) => DecoratedBox(
    decoration: ShapeDecoration(
      color: background,
      shape: const StadiumBorder(),
    ),
    child: Padding(
      padding: const EdgeInsets.fromLTRB(8, 4, 10, 4),
      child: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          Icon(icon, size: 15, color: foreground),
          const SizedBox(width: 4),
          Text(
            label,
            style: Theme.of(context).textTheme.labelMedium
                ?.copyWith(color: foreground),
          ),
        ],
      ),
    ),
  );
}
