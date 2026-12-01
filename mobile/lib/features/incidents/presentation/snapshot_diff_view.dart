import 'package:material_ui/material_ui.dart';
import 'package:yuzuy/app/theme.dart';
import 'package:yuzuy/core/utils/formatters.dart';
import 'package:yuzuy/features/incidents/data/incident_models.dart';
import 'package:yuzuy/features/incidents/data/response_diff.dart';

/// Compares `lastOkSnapshot` ("Último OK") against `failureSnapshot` ("Fallo").
class SnapshotDiffView extends StatelessWidget {
  const SnapshotDiffView({
    required this.lastOk,
    required this.failure,
    super.key,
  });

  final ResponseSnapshot? lastOk;
  final ResponseSnapshot? failure;

  @override
  Widget build(BuildContext context) {
    if (lastOk == null && failure == null) {
      return const Card(
        child: Padding(
          padding: EdgeInsets.all(16),
          child: Text(
            'No hay capturas de respuesta disponibles para este incidente.',
          ),
        ),
      );
    }

    final headersDiff = diffHeaders(
      lastOk?.headers ?? const {},
      failure?.headers ?? const {},
    );
    final beforeBody = formatSnapshotBody(lastOk?.body ?? '');
    final afterBody = formatSnapshotBody(failure?.body ?? '');
    final bodyDiff = diffLines(beforeBody, afterBody);
    final isTruncated =
        (lastOk?.bodyTruncated ?? false) || (failure?.bodyTruncated ?? false);

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      spacing: 12,
      children: [
        _StatusCodeComparison(lastOk: lastOk, failure: failure),
        if (lastOk == null)
          const _NoticeBox(
            text:
                'No hay captura de «Último OK» (el monitor no tenía una '
                'respuesta correcta previa).',
          ),
        if (failure == null)
          const _NoticeBox(
            text:
                'No hay captura de «Fallo» (el error ocurrió antes de recibir '
                'una respuesta HTTP).',
          ),
        _HeadersDiffCard(entries: headersDiff),
        _BodyDiffCard(lines: bodyDiff, truncated: isTruncated),
      ],
    );
  }
}

class _StatusCodeComparison extends StatelessWidget {
  const _StatusCodeComparison({required this.lastOk, required this.failure});

  final ResponseSnapshot? lastOk;
  final ResponseSnapshot? failure;

  @override
  Widget build(BuildContext context) {
    final colors = StatusColors.from(context);
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(14),
        child: Row(
          children: [
            Expanded(
              child: _SnapshotColumn(
                label: 'Último OK',
                snapshot: lastOk,
                accentColor: colors.up.text,
              ),
            ),
            const SizedBox(width: 12),
            Expanded(
              child: _SnapshotColumn(
                label: 'Fallo',
                snapshot: failure,
                accentColor: colors.down.text,
              ),
            ),
          ],
        ),
      ),
    );
  }
}

class _SnapshotColumn extends StatelessWidget {
  const _SnapshotColumn({
    required this.label,
    required this.snapshot,
    required this.accentColor,
  });

  final String label;
  final ResponseSnapshot? snapshot;
  final Color accentColor;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final code = snapshot?.httpStatusCode;
    final codeLabel = snapshot == null
        ? 'Sin captura'
        : code == null
        ? 'Sin código HTTP'
        : 'HTTP $code';

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      spacing: 4,
      children: [
        Text(
          label,
          style: theme.textTheme.labelMedium?.copyWith(color: accentColor),
        ),
        Text(codeLabel, style: AppTheme.mono(theme.textTheme.titleMedium)),
        if (snapshot case final s?)
          Text(
            formatDateTime(s.capturedAt),
            style: theme.textTheme.bodySmall?.copyWith(
              color: theme.colorScheme.onSurfaceVariant,
            ),
          ),
      ],
    );
  }
}

class _NoticeBox extends StatelessWidget {
  const _NoticeBox({required this.text});

  final String text;

  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    return DecoratedBox(
      decoration: BoxDecoration(
        color: scheme.surfaceContainerHighest,
        borderRadius: BorderRadius.circular(10),
      ),
      child: Padding(
        padding: const EdgeInsets.all(12),
        child: Row(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Icon(Icons.info_outline, size: 18, color: scheme.onSurfaceVariant),
            const SizedBox(width: 8),
            Expanded(
              child: Text(
                text,
                style: Theme.of(context).textTheme.bodySmall?.copyWith(
                  color: scheme.onSurfaceVariant,
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }
}

class _HeadersDiffCard extends StatelessWidget {
  const _HeadersDiffCard({required this.entries});

  final List<HeaderDiffEntry> entries;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final colors = StatusColors.from(context);
    final mono = AppTheme.mono(theme.textTheme.bodySmall);

    return Card(
      child: Padding(
        padding: const EdgeInsets.all(14),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          spacing: 8,
          children: [
            Text('Cabeceras de respuesta', style: theme.textTheme.titleSmall),
            if (entries.isEmpty)
              Text(
                'Sin cabeceras registradas.',
                style: theme.textTheme.bodySmall?.copyWith(
                  color: theme.colorScheme.onSurfaceVariant,
                ),
              )
            else
              for (final entry in entries) ...[
                if (entry.kind == HeaderDiffKind.changed) ...[
                  _DiffCodeLine(
                    prefix: '-',
                    text: '${entry.name}: ${entry.before}',
                    background: colors.down.container,
                    foreground: colors.down.onContainer,
                    style: mono,
                  ),
                  _DiffCodeLine(
                    prefix: '+',
                    text: '${entry.name}: ${entry.after}',
                    background: colors.up.container,
                    foreground: colors.up.onContainer,
                    style: mono,
                  ),
                ] else
                  _DiffCodeLine(
                    prefix: switch (entry.kind) {
                      HeaderDiffKind.added => '+',
                      HeaderDiffKind.removed => '-',
                      HeaderDiffKind.unchanged => ' ',
                      HeaderDiffKind.changed => '~',
                    },
                    text: '${entry.name}: ${entry.after ?? entry.before ?? ''}',
                    background: switch (entry.kind) {
                      HeaderDiffKind.added => colors.up.container,
                      HeaderDiffKind.removed => colors.down.container,
                      HeaderDiffKind.unchanged || HeaderDiffKind.changed => null,
                    },
                    foreground: switch (entry.kind) {
                      HeaderDiffKind.added => colors.up.onContainer,
                      HeaderDiffKind.removed => colors.down.onContainer,
                      HeaderDiffKind.unchanged || HeaderDiffKind.changed =>
                        theme.colorScheme.onSurface,
                    },
                    style: mono,
                  ),
              ],
          ],
        ),
      ),
    );
  }
}

class _BodyDiffCard extends StatelessWidget {
  const _BodyDiffCard({required this.lines, required this.truncated});

  final List<DiffLine> lines;
  final bool truncated;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final colors = StatusColors.from(context);
    final mono = AppTheme.mono(theme.textTheme.bodySmall);

    return Card(
      child: Padding(
        padding: const EdgeInsets.all(14),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          spacing: 8,
          children: [
            Text('Cuerpo de la respuesta', style: theme.textTheme.titleSmall),
            if (truncated)
              const _NoticeBox(
                text:
                    'El cuerpo está truncado a 16 KiB para mostrar la '
                    'comparativa.',
              ),
            if (lines.isEmpty)
              Text(
                'Sin cuerpo en la respuesta.',
                style: theme.textTheme.bodySmall?.copyWith(
                  color: theme.colorScheme.onSurfaceVariant,
                ),
              )
            else
              SingleChildScrollView(
                scrollDirection: Axis.horizontal,
                child: IntrinsicWidth(
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: [
                      for (final line in lines)
                        _DiffCodeLine(
                          prefix: switch (line.kind) {
                            DiffLineKind.added => '+',
                            DiffLineKind.removed => '-',
                            DiffLineKind.unchanged => ' ',
                          },
                          text: line.text,
                          background: switch (line.kind) {
                            DiffLineKind.added => colors.up.container,
                            DiffLineKind.removed => colors.down.container,
                            DiffLineKind.unchanged => null,
                          },
                          foreground: switch (line.kind) {
                            DiffLineKind.added => colors.up.onContainer,
                            DiffLineKind.removed => colors.down.onContainer,
                            DiffLineKind.unchanged => theme.colorScheme.onSurface,
                          },
                          style: mono,
                        ),
                    ],
                  ),
                ),
              ),
          ],
        ),
      ),
    );
  }
}

class _DiffCodeLine extends StatelessWidget {
  const _DiffCodeLine({
    required this.prefix,
    required this.text,
    required this.background,
    required this.foreground,
    required this.style,
  });

  final String prefix;
  final String text;
  final Color? background;
  final Color foreground;
  final TextStyle style;

  @override
  Widget build(BuildContext context) => DecoratedBox(
    decoration: BoxDecoration(color: background),
    child: Padding(
      padding: const EdgeInsets.symmetric(horizontal: 6, vertical: 2),
      child: Text('$prefix $text', style: style.copyWith(color: foreground)),
    ),
  );
}
