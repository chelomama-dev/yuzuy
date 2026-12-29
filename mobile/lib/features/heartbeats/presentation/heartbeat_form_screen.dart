import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:material_ui/material_ui.dart';
import 'package:yuzuy/core/routing/routes.dart';
import 'package:yuzuy/core/widgets/discard_changes_dialog.dart';
import 'package:yuzuy/core/widgets/state_views.dart';
import 'package:yuzuy/features/heartbeats/data/heartbeat_models.dart';
import 'package:yuzuy/features/heartbeats/presentation/duration_field.dart';
import 'package:yuzuy/features/heartbeats/presentation/heartbeats_providers.dart';
import 'package:yuzuy/features/monitors/presentation/monitor_validators.dart';
import 'package:yuzuy/features/monitors/presentation/project_field.dart';
import 'package:yuzuy/l10n/l10n.dart';

/// Creates a heartbeat, or edits the one identified by [monitorId].
class HeartbeatFormScreen extends ConsumerWidget {
  const HeartbeatFormScreen({required this.teamId, this.monitorId, super.key});

  final String teamId;
  final String? monitorId;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final id = monitorId;
    if (id == null) return _HeartbeatForm(teamId: teamId);

    final provider = heartbeatDetailProvider((teamId: teamId, monitorId: id));
    final heartbeat = ref.watch(provider);
    // The form takes its initial values once, so a refresh must not replace it.
    if (heartbeat.value case final value?) {
      return _HeartbeatForm(teamId: teamId, initial: value);
    }
    return Scaffold(
      appBar: AppBar(title: Text(context.l10n.editHeartbeat)),
      body: AsyncView(
        value: heartbeat,
        onRetry: () => ref.invalidate(provider),
        builder: (_) => const SizedBox.shrink(),
      ),
    );
  }
}

class _HeartbeatForm extends ConsumerStatefulWidget {
  const _HeartbeatForm({required this.teamId, this.initial});

  final String teamId;
  final HeartbeatDetail? initial;

  @override
  ConsumerState<_HeartbeatForm> createState() => _HeartbeatFormState();
}

class _HeartbeatFormState extends ConsumerState<_HeartbeatForm> {
  final _formKey = GlobalKey<FormState>();
  late final _name = TextEditingController(text: widget.initial?.name);
  late String? _projectId = widget.initial?.projectId;
  late final _period = DurationForm(widget.initial?.periodSeconds ?? 86400);
  late final _grace = DurationForm(widget.initial?.graceSeconds ?? 1800);
  var _dirty = false;
  var _saving = false;

  @override
  void dispose() {
    _name.dispose();
    _period.dispose();
    _grace.dispose();
    super.dispose();
  }

  Future<void> _save() async {
    if (!_formKey.currentState!.validate()) return;
    setState(() => _saving = true);
    final actions = ref.read(heartbeatActionsProvider);
    final draft = HeartbeatDraft(
      projectId: _projectId,
      name: _name.text.trim(),
      periodSeconds: _period.seconds!,
      graceSeconds: _grace.seconds!,
    );
    final initial = widget.initial;
    try {
      if (initial == null) {
        final created = await actions.create(widget.teamId, draft);
        if (!mounted) return;
        setState(() => _dirty = false);
        // Its screen shows the URL that the job has to call.
        context.pushReplacement(
          Routes.heartbeat(widget.teamId, created.monitorId),
        );
      } else {
        await actions.update((
          teamId: widget.teamId,
          monitorId: initial.monitorId,
        ), draft);
        // Pop ignores the unsaved changes guard.
        if (mounted) context.pop();
      }
    } on Object catch (error) {
      if (!mounted) return;
      setState(() => _saving = false);
      showMessage(context, errorMessage(context.l10n, error));
    }
  }

  Future<void> _confirmDiscard() async {
    final discard = await confirmDiscardChanges(context);
    if (discard && mounted) context.pop();
  }

  @override
  Widget build(BuildContext context) {
    final l10n = context.l10n;
    final isEditing = widget.initial != null;

    return PopScope(
      canPop: !_dirty,
      onPopInvokedWithResult: (didPop, result) {
        if (!didPop) _confirmDiscard();
      },
      child: Scaffold(
        appBar: AppBar(
          title: Text(isEditing ? l10n.editHeartbeat : l10n.newHeartbeat),
        ),
        body: SafeArea(
          child: Form(
            key: _formKey,
            onChanged: () {
              if (!_dirty) setState(() => _dirty = true);
            },
            child: SingleChildScrollView(
              padding: const EdgeInsets.fromLTRB(16, 8, 16, 32),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  if (!isEditing) ...[
                    Text(l10n.heartbeatIntro),
                    const SizedBox(height: 16),
                  ],
                  TextFormField(
                    key: const Key('field-name'),
                    controller: _name,
                    textCapitalization: TextCapitalization.sentences,
                    decoration: InputDecoration(
                      labelText: l10n.name,
                      hintText: l10n.heartbeatNameHint,
                    ),
                    validator: (value) => validateMonitorName(l10n, value),
                  ),
                  const SizedBox(height: 12),
                  ProjectField(
                    teamId: widget.teamId,
                    projectId: _projectId,
                    onChanged: (projectId) => setState(() {
                      _projectId = projectId;
                      _dirty = true;
                    }),
                  ),
                  const SizedBox(height: 12),
                  DurationField(
                    key: const Key('field-period'),
                    label: l10n.heartbeatPeriod,
                    hint: l10n.heartbeatPeriodHint,
                    form: _period,
                    limits: heartbeatPeriodLimits,
                    onChanged: () => setState(() => _dirty = true),
                  ),
                  const SizedBox(height: 20),
                  DurationField(
                    key: const Key('field-grace'),
                    label: l10n.heartbeatGrace,
                    hint: l10n.heartbeatGraceHint,
                    form: _grace,
                    limits: heartbeatGraceLimits,
                    onChanged: () => setState(() => _dirty = true),
                  ),
                  const SizedBox(height: 32),
                  FilledButton(
                    onPressed: _saving ? null : _save,
                    child: Text(
                      isEditing ? l10n.saveChanges : l10n.createHeartbeat,
                    ),
                  ),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}
