import 'package:material_ui/material_ui.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:go_router/go_router.dart';
import 'package:yuzuy/app/theme.dart';
import 'package:yuzuy/core/api/api_exception.dart';
import 'package:yuzuy/core/routing/routes.dart';
import 'package:yuzuy/core/utils/curl_parser.dart';
import 'package:yuzuy/core/utils/formatters.dart';
import 'package:yuzuy/core/utils/is_new_server.dart';
import 'package:yuzuy/core/widgets/state_views.dart';
import 'package:yuzuy/features/monitors/data/monitor_models.dart';
import 'package:yuzuy/features/monitors/presentation/assertion_editor.dart';
import 'package:yuzuy/features/monitors/presentation/assertion_labels.dart';
import 'package:yuzuy/features/monitors/presentation/create_project_dialog.dart';
import 'package:yuzuy/features/monitors/presentation/curl_import_dialog.dart';
import 'package:yuzuy/features/monitors/presentation/header_field.dart';
import 'package:yuzuy/features/monitors/presentation/monitor_validators.dart';
import 'package:yuzuy/features/monitors/presentation/monitors_providers.dart';
import 'package:yuzuy/l10n/l10n.dart';

/// Creates a monitor, or edits the one identified by [monitorId].
class MonitorFormScreen extends ConsumerWidget {
  const MonitorFormScreen({required this.teamId, this.monitorId, super.key});

  final String teamId;
  final String? monitorId;

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final id = monitorId;
    if (id == null) return _MonitorForm(teamId: teamId);

    final key = (teamId: teamId, monitorId: id);
    final monitor = ref.watch(monitorDetailProvider(key));
    // The form takes its initial values once, so a refresh must not replace it.
    if (monitor.value case final value?) {
      return _MonitorForm(teamId: teamId, initial: value);
    }
    return Scaffold(
      appBar: AppBar(title: Text(context.l10n.editMonitor)),
      body: AsyncView(
        value: monitor,
        onRetry: () => ref.invalidate(monitorDetailProvider(key)),
        builder: (_) => const SizedBox.shrink(),
      ),
    );
  }
}

/// Five minutes is the free-plan minimum (docs/adr/0006-basic-sql-and-free-plan-limits.md).
const _intervals = [300, 900, 1800, 3600, 21600, 86400];
const _timeouts = [1000, 3000, 5000, 10000, 15000, 20000, 30000];

class _MonitorForm extends ConsumerStatefulWidget {
  const _MonitorForm({required this.teamId, this.initial});

  final String teamId;
  final MonitorDetail? initial;

  @override
  ConsumerState<_MonitorForm> createState() => _MonitorFormState();
}

class _MonitorFormState extends ConsumerState<_MonitorForm> {
  final _formKey = GlobalKey<FormState>();
  late final _name = TextEditingController(text: widget.initial?.name);
  late final _url = TextEditingController(text: widget.initial?.url);
  final _body = TextEditingController();
  late String _method = widget.initial?.httpMethod ?? 'GET';
  late String? _projectId = widget.initial?.projectId;
  late int _interval = widget.initial?.intervalSeconds ?? 300;
  late int _timeout = widget.initial?.timeoutMs ?? 10000;
  late final List<AssertionForm> _assertions =
      widget.initial?.assertions.map(AssertionForm.from).toList() ??
      [AssertionForm.suggested(AssertionType.statusCode)];
  final _headers = <HeaderForm>[];

  /// Removed rows, disposed with the screen: their fields may still be built.
  final _discarded = <VoidCallback>[];
  var _curlWarnings = <String>[];

  // Stored headers and body cannot be read back, only kept or replaced.
  var _replaceHeaders = false;
  var _replaceBody = false;

  var _dirty = false;
  var _saving = false;

  bool get _isEditing => widget.initial != null;

  bool get _keepsHeaders => _isEditing && !_replaceHeaders;

  bool get _keepsBody => widget.initial?.hasBody == true && !_replaceBody;

  bool get _losesSecrets {
    final initial = widget.initial;
    return initial != null &&
        ((initial.headerNames.isNotEmpty && _keepsHeaders) || _keepsBody) &&
        isNewServer(initial.url, _url.text);
  }

  bool get _showsBody =>
      _body.text.isNotEmpty ||
      _replaceBody ||
      const ['POST', 'PUT', 'PATCH', 'DELETE'].contains(_method);

  @override
  void dispose() {
    _name.dispose();
    _url.dispose();
    _body.dispose();
    for (final header in _headers) {
      header.dispose();
    }
    for (final assertion in _assertions) {
      assertion.dispose();
    }
    for (final dispose in _discarded) {
      dispose();
    }
    super.dispose();
  }

  void _change(VoidCallback change) {
    setState(() {
      change();
      _dirty = true;
    });
  }

  Future<void> _pasteCurl() async {
    final request = await showCurlImportDialog(context);
    if (request == null || !mounted) return;
    _change(() => _apply(request));
  }

  void _apply(CurlRequest request) {
    final l10n = context.l10n;
    _curlWarnings = [
      for (final w in request.warnings) curlWarningLabel(l10n, w),
    ];

    if (httpMethods.contains(request.method)) {
      _method = request.method;
    } else {
      _curlWarnings.add(l10n.curlMethodUnsupported(request.method));
    }
    _url.text = request.url;
    if (_name.text.trim().isEmpty) {
      final uri = Uri.tryParse(request.url);
      if (uri != null) {
        final name = '${uri.host}${uri.path == '/' ? '' : uri.path}';
        _name.text = name.length > 120 ? name.substring(0, 120) : name;
      }
    }

    if (request.headers.isNotEmpty) {
      _discarded.addAll(_headers.map((header) => header.dispose));
      _headers
        ..clear()
        ..addAll([
          for (final MapEntry(:key, :value) in request.headers.entries.take(
            maxHeaders,
          ))
            HeaderForm(name: key, value: value),
        ]);
      _replaceHeaders = true;
      if (request.headers.length > maxHeaders) {
        _curlWarnings.add(l10n.curlTooManyHeaders(maxHeaders));
      }
    }
    if (request.body case final body?) {
      _body.text = body;
      _replaceBody = true;
    }
  }

  MonitorDraft _draft() {
    final headers = {
      for (final header in _headers) header.name.text.trim(): header.value.text,
    };
    final sendsBody = _method != 'HEAD' && _body.text.isNotEmpty;
    return MonitorDraft(
      projectId: _projectId,
      name: _name.text.trim(),
      url: _url.text.trim(),
      httpMethod: _method,
      headers: headers.isEmpty ? null : headers,
      body: sendsBody ? _body.text : null,
      intervalSeconds: _interval,
      timeoutMs: _timeout,
      assertions: [for (final a in _assertions) a.toAssertion()],
    );
  }

  Future<void> _save() async {
    final invalid = _formKey.currentState!.validateGranularly();
    if (invalid.isNotEmpty) {
      // A snack bar would cover the button; show the first problem instead.
      await Scrollable.ensureVisible(
        invalid.first.context,
        alignment: 0.1,
        duration: const Duration(milliseconds: 200),
        curve: Curves.easeOutCubic,
      );
      return;
    }
    setState(() => _saving = true);
    final actions = ref.read(monitorActionsProvider);
    final draft = _draft();
    final initial = widget.initial;
    try {
      if (initial == null) {
        final created = await actions.create(widget.teamId, draft);
        if (!mounted) return;
        setState(() => _dirty = false);
        context.pushReplacement(
          Routes.monitor(widget.teamId, created.monitorId),
        );
      } else {
        final patch = MonitorPatch.diff(
          initial,
          draft,
          replaceHeaders: _replaceHeaders,
          replaceBody: _replaceBody || (!initial.hasBody && draft.body != null),
        );
        if (!patch.isEmpty) {
          await actions.update((
            teamId: widget.teamId,
            monitorId: initial.monitorId,
          ), patch);
        }
        if (!mounted) return;
        // Pop ignores the unsaved changes guard.
        context.pop();
      }
    } on Object catch (error) {
      if (!mounted) return;
      setState(() {
        _saving = false;
        if (error case ApiException(statusCode: 400, :final errors)) {
          final byIndex = assertionServerErrors(context.l10n, errors);
          for (final (index, assertion) in _assertions.indexed) {
            assertion.serverErrors
              ..clear()
              ..addAll(byIndex[index] ?? const {});
          }
        }
      });
      showMessage(context, errorMessage(context.l10n, error));
    }
  }

  Future<void> _confirmDiscard() async {
    final discard = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: Text(context.l10n.discardChangesTitle),
        actions: [
          TextButton(
            onPressed: () => Navigator.of(context).pop(false),
            child: Text(context.l10n.keepEditing),
          ),
          TextButton(
            onPressed: () => Navigator.of(context).pop(true),
            child: Text(context.l10n.discard),
          ),
        ],
      ),
    );
    if (discard == true && mounted) context.pop();
  }

  @override
  Widget build(BuildContext context) {
    final l10n = context.l10n;
    final theme = Theme.of(context);
    final mono = AppTheme.mono(theme.textTheme.bodyMedium);

    return PopScope(
      canPop: !_dirty,
      onPopInvokedWithResult: (didPop, result) {
        if (!didPop) _confirmDiscard();
      },
      child: Scaffold(
        appBar: AppBar(
          title: Text(_isEditing ? l10n.editMonitor : l10n.newMonitor),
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
                  OutlinedButton.icon(
                    onPressed: _pasteCurl,
                    icon: const Icon(Icons.content_paste),
                    label: Text(l10n.pasteCurl),
                  ),
                  if (_curlWarnings.isNotEmpty) ...[
                    const SizedBox(height: 8),
                    _Notice(
                      '${l10n.importedWithWarnings}\n'
                      '${_curlWarnings.join('\n')}',
                    ),
                  ],
                  SectionTitle(l10n.requestSection),
                  TextFormField(
                    key: const Key('field-name'),
                    controller: _name,
                    textCapitalization: TextCapitalization.sentences,
                    decoration: InputDecoration(labelText: l10n.name),
                    validator: (value) => validateMonitorName(l10n, value),
                  ),
                  const SizedBox(height: 12),
                  Row(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    spacing: 8,
                    children: [
                      SizedBox(
                        // Grows with the system font so "DELETE" stays whole.
                        width: MediaQuery.textScalerOf(context)
                            .scale(120)
                            .clamp(120, 180),
                        child: DropdownButtonFormField<String>(
                          // Rebuilt when a cURL import changes the method.
                          key: ValueKey('method-$_method'),
                          initialValue: _method,
                          isExpanded: true,
                          decoration: InputDecoration(labelText: l10n.method),
                          items: [
                            for (final method in httpMethods)
                              DropdownMenuItem(
                                value: method,
                                child: Text(method),
                              ),
                          ],
                          onChanged: (method) =>
                              _change(() => _method = method!),
                        ),
                      ),
                      Expanded(
                        child: TextFormField(
                          key: const Key('field-url'),
                          controller: _url,
                          autocorrect: false,
                          keyboardType: TextInputType.url,
                          minLines: 1,
                          maxLines: 3,
                          style: mono,
                          decoration: const InputDecoration(
                            labelText: 'URL',
                            hintText: 'https://…',
                          ),
                          validator: (value) => validateMonitorUrl(l10n, value),
                        ),
                      ),
                    ],
                  ),
                  // Follows the URL as it is typed.
                  ListenableBuilder(
                    listenable: _url,
                    builder: (_, _) => _losesSecrets
                        ? Padding(
                            padding: const EdgeInsets.only(top: 12),
                            child: Semantics(
                              liveRegion: true,
                              child: _Notice(l10n.newServerNotice),
                            ),
                          )
                        : const SizedBox.shrink(),
                  ),
                  const SizedBox(height: 12),
                  _projectField(),
                  SectionTitle(l10n.headersSection),
                  ..._headerSection(),
                  if (_keepsBody || (_showsBody && _method != 'HEAD')) ...[
                    SectionTitle(l10n.bodySection),
                    ..._bodySection(mono),
                  ],
                  SectionTitle(l10n.frequencySection),
                  _frequencyFields(),
                  SectionTitle(l10n.assertionsSection),
                  ..._assertionSection(),
                  const SizedBox(height: 32),
                  FilledButton(
                    onPressed: _saving ? null : _save,
                    child: Text(
                      _isEditing ? l10n.saveChanges : l10n.createMonitor,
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

  Widget _projectField() {
    final projects =
        ref.watch(projectsProvider(widget.teamId)).value ?? const <Project>[];
    final known = projects.any((p) => p.projectId == _projectId);
    final l10n = context.l10n;
    final dropdown = DropdownButtonFormField<String?>(
      key: ValueKey('project-${projects.length}-$_projectId'),
      initialValue: _projectId,
      isExpanded: true,
      decoration: InputDecoration(labelText: l10n.project),
      items: [
        DropdownMenuItem(child: Text(l10n.noProject)),
        for (final project in projects)
          DropdownMenuItem(value: project.projectId, child: Text(project.name)),
        // Keeps the current value while the projects load.
        if (_projectId != null && !known)
          DropdownMenuItem(value: _projectId, child: Text(l10n.currentProject)),
      ],
      onChanged: (projectId) => _change(() => _projectId = projectId),
    );
    return Column(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        dropdown,
        TextButton.icon(
          onPressed: _createProject,
          icon: const Icon(Icons.create_new_folder_outlined),
          label: Text(l10n.newProject),
        ),
      ],
    );
  }

  Future<void> _createProject() async {
    final project = await showCreateProjectDialog(context, widget.teamId);
    if (project != null && mounted) {
      _change(() => _projectId = project.projectId);
    }
  }

  List<Widget> _headerSection() {
    final l10n = context.l10n;
    final initial = widget.initial;
    if (_keepsHeaders && initial != null) {
      return [
        if (initial.headerNames.isEmpty)
          Text(l10n.noSavedHeaders)
        else ...[
          Text(l10n.savedHeadersEncrypted),
          const SizedBox(height: 4),
          Text(
            initial.headerNames.join(', '),
            style: AppTheme.mono(Theme.of(context).textTheme.bodyMedium),
          ),
        ],
        const SizedBox(height: 8),
        Align(
          alignment: Alignment.centerLeft,
          child: OutlinedButton(
            onPressed: () => _change(() => _replaceHeaders = true),
            child: Text(l10n.replaceHeaders),
          ),
        ),
      ];
    }

    return [
      if (_isEditing) ...[
        _Notice(l10n.replaceHeadersNotice),
        const SizedBox(height: 12),
      ],
      for (final (index, header) in _headers.indexed)
        Padding(
          key: ObjectKey(header),
          padding: const EdgeInsets.only(bottom: 16),
          child: HeaderField(
            index: index,
            header: header,
            otherNames: () => [
              for (final other in _headers)
                if (other != header) other.name.text,
            ],
            onChanged: () => _change(() {}),
            onRemove: () => _change(() {
              _headers.remove(header);
              _discarded.add(header.dispose);
            }),
          ),
        ),
      Wrap(
        spacing: 8,
        children: [
          TextButton.icon(
            onPressed: _headers.length >= maxHeaders
                ? null
                : () => _change(() => _headers.add(HeaderForm())),
            icon: const Icon(Icons.add),
            label: Text(l10n.addHeader),
          ),
          if (_isEditing)
            TextButton(
              onPressed: () => _change(() {
                _replaceHeaders = false;
                _discarded.addAll(_headers.map((header) => header.dispose));
                _headers.clear();
              }),
              child: Text(l10n.keepSavedHeaders),
            ),
        ],
      ),
    ];
  }

  List<Widget> _bodySection(TextStyle mono) {
    final l10n = context.l10n;
    if (_keepsBody) {
      return [
        Text(l10n.savedBodyHidden),
        const SizedBox(height: 8),
        Wrap(
          spacing: 8,
          children: [
            OutlinedButton(
              onPressed: () => _change(() => _replaceBody = true),
              child: Text(l10n.replaceBody),
            ),
          ],
        ),
      ];
    }
    return [
      TextFormField(
        key: const Key('field-body'),
        controller: _body,
        autocorrect: false,
        enableSuggestions: false,
        minLines: 3,
        maxLines: 10,
        style: mono,
        decoration: InputDecoration(
          labelText: l10n.requestBody,
          alignLabelWithHint: true,
          helperText: widget.initial?.hasBody == true
              ? l10n.emptyBodyDeletes
              : l10n.storedEncrypted,
        ),
        validator: (value) => validateBody(l10n, value),
      ),
    ];
  }

  Widget _frequencyFields() => Column(
    spacing: 12,
    children: [
      DropdownButtonFormField<int>(
        initialValue: _interval,
        isExpanded: true,
        decoration: InputDecoration(
          labelText: context.l10n.interval,
          helperText: context.l10n.intervalHint,
        ),
        items: [
          for (final value in {..._intervals, _interval}.toList()..sort())
            DropdownMenuItem(value: value, child: Text(formatSeconds(value))),
        ],
        onChanged: (value) => _change(() => _interval = value!),
      ),
      DropdownButtonFormField<int>(
        initialValue: _timeout,
        isExpanded: true,
        decoration: InputDecoration(labelText: context.l10n.timeout),
        items: [
          for (final value in {..._timeouts, _timeout}.toList()..sort())
            DropdownMenuItem(
              value: value,
              child: Text(
                value % 1000 == 0 ? '${value ~/ 1000} s' : '$value ms',
              ),
            ),
        ],
        onChanged: (value) => _change(() => _timeout = value!),
      ),
    ],
  );

  List<Widget> _assertionSection() => [
    if (_assertions.isEmpty) Text(context.l10n.noAssertionsHint),
    for (final (index, assertion) in _assertions.indexed)
      Padding(
        key: ObjectKey(assertion),
        padding: const EdgeInsets.only(bottom: 8),
        child: AssertionEditor(
          index: index,
          assertion: assertion,
          onChanged: () => _change(() {}),
          onRemove: () => _change(() {
            _assertions.remove(assertion);
            _discarded.add(assertion.dispose);
          }),
        ),
      ),
    Align(
      alignment: Alignment.centerLeft,
      child: MenuAnchor(
        menuChildren: [
          for (final type in AssertionType.values)
            MenuItemButton(
              onPressed: () =>
                  _change(() => _assertions.add(AssertionForm.suggested(type))),
              child: Text(assertionTypeLabel(context.l10n, type)),
            ),
        ],
        builder: (context, controller, child) => TextButton.icon(
          onPressed: () =>
              controller.isOpen ? controller.close() : controller.open(),
          icon: const Icon(Icons.add),
          label: Text(context.l10n.addAssertion),
        ),
      ),
    ),
  ];
}

class _Notice extends StatelessWidget {
  const _Notice(this.text);

  final String text;

  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    return DecoratedBox(
      decoration: BoxDecoration(
        color: scheme.secondaryContainer,
        borderRadius: BorderRadius.circular(8),
      ),
      child: Padding(
        padding: const EdgeInsets.all(12),
        child: Text(text, style: TextStyle(color: scheme.onSecondaryContainer)),
      ),
    );
  }
}
