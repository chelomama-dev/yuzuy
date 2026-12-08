import 'dart:async';

import 'package:material_ui/material_ui.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:yuzuy/app/theme.dart';
import 'package:yuzuy/core/local_checker/local_check_runner.dart';
import 'package:yuzuy/core/models/monitor_status.dart';
import 'package:yuzuy/core/providers.dart';
import 'package:yuzuy/core/routing/routes.dart';
import 'package:yuzuy/core/utils/formatters.dart';
import 'package:yuzuy/core/widgets/state_views.dart';
import 'package:yuzuy/core/widgets/status_badge.dart';
import 'package:yuzuy/features/monitors/data/monitor_models.dart';
import 'package:yuzuy/features/monitors/presentation/assertion_labels.dart';
import 'package:yuzuy/features/monitors/presentation/check_history_bar.dart';
import 'package:yuzuy/features/monitors/presentation/latency_breakdown.dart';
import 'package:yuzuy/features/monitors/presentation/local_check_sheet.dart';
import 'package:yuzuy/features/monitors/presentation/monitors_providers.dart';
import 'package:yuzuy/features/monitors/presentation/ssl_card.dart';

class MonitorDetailScreen extends ConsumerStatefulWidget {
  const MonitorDetailScreen({
    required this.teamId,
    required this.monitorId,
    super.key,
  });

  final String teamId;
  final String monitorId;

  @override
  ConsumerState<MonitorDetailScreen> createState() =>
      _MonitorDetailScreenState();
}

class _MonitorDetailScreenState extends ConsumerState<MonitorDetailScreen> {
  var _checking = false;
  var _checkingLocally = false;
  var _toggling = false;
  var _deleting = false;

  /// A new monitor gets its first check within seconds: look again until it
  /// lands, for a while.
  static const _pendingPollInterval = Duration(seconds: 3);
  static const _pendingPollLimit = Duration(minutes: 2);
  late final DateTime _openedAt = ref.read(clockProvider)();
  Timer? _pendingPoll;

  MonitorKey get _key => (teamId: widget.teamId, monitorId: widget.monitorId);

  @override
  void initState() {
    super.initState();
    ref.listenManual(
      monitorDetailProvider(_key),
      _onMonitor,
      fireImmediately: true,
    );
  }

  @override
  void dispose() {
    _pendingPoll?.cancel();
    super.dispose();
  }

  void _onMonitor(
    AsyncValue<MonitorDetail>? previous,
    AsyncValue<MonitorDetail> next,
  ) {
    final status = next.value?.status;
    if (status == null) return;
    if (previous?.value?.status == MonitorStatus.pending &&
        status != MonitorStatus.pending) {
      // The first result landed: bring in its check and the list's status.
      ref
        ..invalidate(checksProvider(_key))
        ..invalidate(monitorsProvider(widget.teamId));
    }

    _pendingPoll?.cancel();
    final waited = ref.read(clockProvider)().difference(_openedAt);
    if (status == MonitorStatus.pending && waited < _pendingPollLimit) {
      _pendingPoll = Timer(_pendingPollInterval, () {
        if (mounted) ref.invalidate(monitorDetailProvider(_key));
      });
    }
  }

  MonitorActions get _actions => ref.read(monitorActionsProvider);

  Future<void> _checkNow() async {
    setState(() => _checking = true);
    try {
      final result = await _actions.checkNow(_key);
      if (mounted) {
        showMessage(
          context,
          'Comprobación completada: ${statusLabel(result.status)} en '
          '${formatMs(result.totalMs)}.',
        );
      }
    } on Object catch (error) {
      if (mounted) showMessage(context, errorMessage(error));
    }
    if (mounted) setState(() => _checking = false);
  }

  Future<void> _checkLocally(MonitorDetail monitor) async {
    setState(() => _checkingLocally = true);
    try {
      final result = await ref.read(localCheckRunnerProvider).run(monitor);
      if (!mounted) return;
      setState(() => _checkingLocally = false);
      await showLocalCheckResultSheet(
        context,
        monitor: monitor,
        result: result,
      );
    } on Object catch (error) {
      if (mounted) {
        setState(() => _checkingLocally = false);
        showMessage(context, errorMessage(error));
      }
    }
  }

  Future<void> _setActive(bool active) async {
    setState(() => _toggling = true);
    try {
      await _actions.update(_key, MonitorPatch.pause(!active));
    } on Object catch (error) {
      if (mounted) showMessage(context, errorMessage(error));
    }
    if (mounted) setState(() => _toggling = false);
  }

  Future<void> _delete(MonitorDetail monitor) async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: const Text('¿Eliminar el monitor?'),
        content: Text(
          'Se borrarán «${monitor.name}» y su historial. No se puede deshacer.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.of(context).pop(false),
            child: const Text('Cancelar'),
          ),
          TextButton(
            style: TextButton.styleFrom(
              foregroundColor: Theme.of(context).colorScheme.error,
            ),
            onPressed: () => Navigator.of(context).pop(true),
            child: const Text('Eliminar'),
          ),
        ],
      ),
    );
    if (confirmed != true || !mounted) return;

    setState(() => _deleting = true);
    try {
      await _actions.delete(_key);
      if (mounted) context.go(Routes.dashboard);
    } on Object catch (error) {
      if (!mounted) return;
      setState(() => _deleting = false);
      showMessage(context, errorMessage(error));
    }
  }

  Future<void> _refresh() async {
    ref
      ..invalidate(monitorDetailProvider(_key))
      ..invalidate(checksProvider(_key));
    try {
      await ref.read(monitorDetailProvider(_key).future);
    } on Object {
      // The view shows the failure.
    }
  }

  @override
  Widget build(BuildContext context) {
    final monitor = ref.watch(monitorDetailProvider(_key));
    final value = monitor.value;

    return Scaffold(
      appBar: AppBar(
        title: Text(value?.name ?? 'Monitor'),
        actions: value == null
            ? null
            : [
                IconButton(
                  tooltip: 'Editar',
                  onPressed: () => context.push(
                    Routes.editMonitor(widget.teamId, widget.monitorId),
                  ),
                  icon: const Icon(Icons.edit),
                ),
                PopupMenuButton<void>(
                  tooltip: 'Más opciones',
                  enabled: !_deleting,
                  itemBuilder: (context) => [
                    PopupMenuItem(
                      onTap: () => _delete(value),
                      child: const Text('Eliminar monitor'),
                    ),
                  ],
                ),
              ],
      ),
      body: SafeArea(
        child: AsyncView(
          value: monitor,
          onRetry: () => ref.invalidate(monitorDetailProvider(_key)),
          builder: (data) => RefreshIndicator(
            onRefresh: _refresh,
            child: SingleChildScrollView(
              physics: const AlwaysScrollableScrollPhysics(),
              padding: const EdgeInsets.fromLTRB(16, 8, 16, 32),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  _Header(monitor: data),
                  const SizedBox(height: 16),
                  FilledButton.icon(
                    onPressed: _checking ? null : _checkNow,
                    icon: _checking
                        ? const SizedBox.square(
                            dimension: 18,
                            child: CircularProgressIndicator(strokeWidth: 2),
                          )
                        : const Icon(Icons.play_arrow),
                    label: const Text('Probar ahora'),
                  ),
                  const SizedBox(height: 8),
                  OutlinedButton.icon(
                    onPressed: _checkingLocally
                        ? null
                        : () => _checkLocally(data),
                    icon: _checkingLocally
                        ? const SizedBox.square(
                            dimension: 18,
                            child: CircularProgressIndicator(strokeWidth: 2),
                          )
                        : const Icon(Icons.smartphone),
                    label: const Text('Probar desde mi dispositivo'),
                  ),
                  const SizedBox(height: 4),
                  TextButton.icon(
                    onPressed: () => context.push(
                      Routes.incidents(
                        widget.teamId,
                        monitorId: widget.monitorId,
                      ),
                    ),
                    icon: const Icon(Icons.notifications_active_outlined),
                    label: const Text('Ver incidentes de este monitor'),
                  ),
                  SwitchListTile(
                    contentPadding: EdgeInsets.zero,
                    title: const Text('Monitorización activa'),
                    value: !data.isPaused,
                    onChanged: _toggling ? null : _setActive,
                  ),
                  _History(monitorKey: _key),
                  const SectionTitle('Certificado SSL'),
                  SslCard(monitor: data),
                  const SectionTitle('Aserciones'),
                  _Assertions(assertions: data.assertions),
                  if (data.headerNames.isNotEmpty || data.hasBody)
                    ..._secrets(data),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }

  List<Widget> _secrets(MonitorDetail monitor) => [
    const SectionTitle('Petición'),
    if (monitor.headerNames.isNotEmpty) ...[
      const Text('Cabeceras guardadas cifradas'),
      Text(
        monitor.headerNames.join(', '),
        style: AppTheme.mono(Theme.of(context).textTheme.bodyMedium),
      ),
    ],
    if (monitor.hasBody) const Text('Cuerpo guardado cifrado'),
  ];
}

class _Header extends ConsumerWidget {
  const _Header({required this.monitor});

  final MonitorDetail monitor;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final theme = Theme.of(context);
    final muted = theme.textTheme.bodyMedium?.copyWith(
      color: theme.colorScheme.onSurfaceVariant,
    );
    final lastCheck = monitor.lastCheckedAt;

    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      spacing: 6,
      children: [
        StatusBadge(monitor.status),
        SelectableText(
          monitor.url,
          style: AppTheme.mono(theme.textTheme.bodyLarge),
        ),
        Text(
          '${monitor.httpMethod} · cada '
          '${formatSeconds(monitor.intervalSeconds)} · uptime 24 h '
          '${formatPercent(monitor.uptime24hPercent)}',
          style: muted,
        ),
        Text(
          lastCheck == null
              ? monitor.status == MonitorStatus.pending
                    ? 'Esperando la primera comprobación…'
                    : 'Sin comprobar todavía'
              : 'Última comprobación '
                    '${formatRelative(lastCheck, ref.watch(clockProvider)())}',
          style: muted,
        ),
      ],
    );
  }
}

class _History extends ConsumerStatefulWidget {
  const _History({required this.monitorKey});

  final MonitorKey monitorKey;

  @override
  ConsumerState<_History> createState() => _HistoryState();
}

class _HistoryState extends ConsumerState<_History> {
  /// `null` follows the latest check.
  int? _selectedId;

  @override
  Widget build(BuildContext context) {
    final provider = checksProvider(widget.monitorKey);
    final checks = ref.watch(provider);

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        const SectionTitle('Historial reciente'),
        switch (checks) {
          AsyncValue(:final value?) when value.isEmpty => const Text(
            'Todavía no hay comprobaciones.',
          ),
          AsyncValue(:final value?) => _content(value),
          AsyncValue(isLoading: true) => const LoadingView(),
          AsyncValue(:final error?) => Column(
            children: [
              Text(errorMessage(error)),
              TextButton(
                onPressed: () => ref.invalidate(provider),
                child: const Text('Reintentar'),
              ),
            ],
          ),
          _ => const LoadingView(),
        },
      ],
    );
  }

  Widget _content(List<CheckResult> newestFirst) {
    final theme = Theme.of(context);
    final checks = newestFirst.reversed.toList();
    var selected = checks.indexWhere((c) => c.checkResultId == _selectedId);
    if (selected < 0) selected = checks.length - 1;
    final check = checks[selected];
    final code = check.httpStatusCode;

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        CheckHistoryBar(
          key: const Key('check-history-bar'),
          checks: checks,
          selected: selected,
          onSelected: (index) => setState(
            () => _selectedId = index == checks.length - 1
                ? null
                : checks[index].checkResultId,
          ),
        ),
        const SizedBox(height: 8),
        Row(
          children: [
            Icon(
              statusIcon(check.status),
              size: 18,
              semanticLabel: statusLabel(check.status),
              color: StatusColors.from(context).of(check.status).text,
            ),
            const SizedBox(width: 6),
            Expanded(
              child: Text(
                '${code == null ? 'Sin respuesta' : 'HTTP $code'} · '
                '${formatMs(check.totalMs)} · '
                '${formatRelative(check.executedAt, ref.watch(clockProvider)())}',
                style: theme.textTheme.titleSmall,
              ),
            ),
          ],
        ),
        if (check.errorSummary case final summary?) ...[
          const SizedBox(height: 4),
          Text(
            summary,
            style: theme.textTheme.bodyMedium?.copyWith(
              color: StatusColors.from(context).of(check.status).text,
            ),
          ),
        ],
        const SectionTitle('Latencia'),
        LatencyBreakdown(check: check),
      ],
    );
  }
}

class _Assertions extends StatelessWidget {
  const _Assertions({required this.assertions});

  final List<Assertion> assertions;

  @override
  Widget build(BuildContext context) {
    if (assertions.isEmpty) return const Text('Sin aserciones.');
    final colors = StatusColors.from(context);

    return Column(
      children: [
        for (final assertion in assertions)
          Padding(
            padding: const EdgeInsets.symmetric(vertical: 4),
            child: MergeSemantics(
              child: Row(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Icon(
                    assertion.severity == AssertionSeverity.down
                        ? Icons.cancel_outlined
                        : Icons.warning_amber_rounded,
                    size: 20,
                    semanticLabel:
                        'Si falla: ${severityLabel(assertion.severity)}',
                    color: assertion.severity == AssertionSeverity.down
                        ? colors.down.text
                        : colors.degraded.text,
                  ),
                  const SizedBox(width: 8),
                  Expanded(child: Text(describeAssertion(assertion))),
                ],
              ),
            ),
          ),
      ],
    );
  }
}
