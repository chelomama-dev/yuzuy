import 'package:flutter/foundation.dart';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:yuzuy/app/theme.dart';
import 'package:yuzuy/core/auth/auth_state.dart';
import 'package:yuzuy/core/config/app_config.dart';
import 'package:yuzuy/core/links/link_opener.dart';
import 'package:yuzuy/core/preferences/theme_mode_provider.dart';
import 'package:yuzuy/core/providers.dart';
import 'package:yuzuy/core/widgets/state_views.dart';
import 'package:yuzuy/features/settings/data/me_repository.dart';
import 'package:yuzuy/features/settings/presentation/settings_providers.dart';
import 'package:yuzuy/features/teams/data/team_models.dart';
import 'package:yuzuy/features/teams/presentation/teams_providers.dart';

/// Common IANA time zones offered in the selector.
const supportedTimeZones = <String>[
  'Europe/Madrid',
  'UTC',
  'Atlantic/Canary',
  'America/Mexico_City',
  'America/Bogota',
  'America/Argentina/Buenos_Aires',
  'America/New_York',
];

class SettingsScreen extends ConsumerWidget {
  const SettingsScreen({super.key});

  @override
  Widget build(BuildContext context, WidgetRef ref) {
    final me = ref.watch(meProvider);

    return Scaffold(
      appBar: AppBar(title: const Text('Ajustes')),
      body: SafeArea(
        child: AsyncView(
          value: me,
          onRetry: () => ref.invalidate(meProvider),
          builder: (profile) => _SettingsForm(profile: profile),
        ),
      ),
    );
  }
}

class _SettingsForm extends ConsumerStatefulWidget {
  const _SettingsForm({required this.profile});

  final Me profile;

  @override
  ConsumerState<_SettingsForm> createState() => _SettingsFormState();
}

class _SettingsFormState extends ConsumerState<_SettingsForm> {
  late String _timeZone;
  late bool _quietHoursEnabled;
  late TimeOfDay _quietStart;
  late TimeOfDay _quietEnd;
  late bool _emailAlertsEnabled;
  var _saving = false;
  var _deleting = false;

  @override
  void initState() {
    super.initState();
    _syncFromProfile(widget.profile);
  }

  @override
  void didUpdateWidget(covariant _SettingsForm oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (oldWidget.profile != widget.profile) {
      _syncFromProfile(widget.profile);
    }
  }

  void _syncFromProfile(Me profile) {
    _timeZone = profile.timeZone;
    _quietHoursEnabled =
        profile.quietHoursStart != null && profile.quietHoursEnd != null;
    _quietStart =
        _parseTime(profile.quietHoursStart) ??
        const TimeOfDay(hour: 23, minute: 0);
    _quietEnd =
        _parseTime(profile.quietHoursEnd) ??
        const TimeOfDay(hour: 7, minute: 0);
    _emailAlertsEnabled = profile.emailAlertsEnabled;
  }

  bool get _hasChanges {
    final start = _quietHoursEnabled ? _formatTime(_quietStart) : null;
    final end = _quietHoursEnabled ? _formatTime(_quietEnd) : null;
    return _timeZone != widget.profile.timeZone ||
        start != widget.profile.quietHoursStart ||
        end != widget.profile.quietHoursEnd ||
        _emailAlertsEnabled != widget.profile.emailAlertsEnabled;
  }

  Future<void> _pickTime({required bool isStart}) async {
    final picked = await showTimePicker(
      context: context,
      initialTime: isStart ? _quietStart : _quietEnd,
      helpText: isStart ? 'Hora de inicio' : 'Hora de fin',
      cancelText: 'Cancelar',
      confirmText: 'Aceptar',
      builder: (context, child) => MediaQuery(
        data: MediaQuery.of(context).copyWith(alwaysUse24HourFormat: true),
        child: child!,
      ),
    );
    if (picked == null) return;
    setState(() {
      if (isStart) {
        _quietStart = picked;
      } else {
        _quietEnd = picked;
      }
    });
  }

  Future<void> _save() async {
    setState(() => _saving = true);
    try {
      final patch = MePreferencesPatch(
        timeZone: _timeZone,
        quietHoursStart: _quietHoursEnabled ? _formatTime(_quietStart) : null,
        quietHoursEnd: _quietHoursEnabled ? _formatTime(_quietEnd) : null,
        emailAlertsEnabled: _emailAlertsEnabled,
      );
      await ref.read(settingsActionsProvider).savePreferences(patch);
      if (mounted) showMessage(context, 'Ajustes guardados.');
    } on Object catch (error) {
      if (mounted) showMessage(context, errorMessage(error));
    }
    if (mounted) setState(() => _saving = false);
  }

  Future<void> _confirmDeleteAccount() async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        title: const Text('¿Eliminar tu cuenta?'),
        content: const Text(
          'Esta acción eliminará permanentemente tu perfil, tus dispositivos '
          'registrados y los equipos donde seas el único miembro. '
          'No se puede deshacer.',
        ),
        actions: [
          TextButton(
            onPressed: () => Navigator.of(context).pop(false),
            child: const Text('Cancelar'),
          ),
          FilledButton(
            key: const Key('confirm-delete-account-button'),
            style: FilledButton.styleFrom(
              backgroundColor: Theme.of(context).colorScheme.error,
              foregroundColor: Theme.of(context).colorScheme.onError,
            ),
            onPressed: () => Navigator.of(context).pop(true),
            child: const Text('Eliminar cuenta'),
          ),
        ],
      ),
    );
    if (confirmed != true || !mounted) return;

    setState(() => _deleting = true);
    try {
      await ref.read(settingsActionsProvider).deleteAccount();
      if (mounted) showMessage(context, 'Cuenta eliminada.');
    } on Object catch (error) {
      if (mounted) showMessage(context, errorMessage(error));
    } finally {
      if (mounted) setState(() => _deleting = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final config = ref.watch(appConfigProvider);
    final zones = [
      if (!supportedTimeZones.contains(_timeZone)) _timeZone,
      ...supportedTimeZones,
    ];

    return ListView(
      padding: const EdgeInsets.fromLTRB(16, 12, 16, 32),
      children: [
        _ProfileCard(
          profile: widget.profile,
          modeBadge: config.demoMode
              ? 'Modo demo'
              : !kReleaseMode
              ? 'Modo desarrollo'
              : null,
        ),
        const SectionTitle('Apariencia'),
        const _ThemeModeSelector(),
        const SectionTitle('Zona horaria'),
        DropdownButtonFormField<String>(
          key: const Key('timezone-dropdown'),
          isExpanded: true,
          initialValue: _timeZone,
          decoration: const InputDecoration(
            labelText: 'Zona horaria (IANA)',
            prefixIcon: Icon(Icons.public),
          ),
          items: [
            for (final zone in zones)
              DropdownMenuItem(value: zone, child: Text(zone)),
          ],
          onChanged: _saving
              ? null
              : (value) {
                  if (value != null) setState(() => _timeZone = value);
                },
        ),
        const SectionTitle('Horas de silencio'),
        Card(
          child: Column(
            children: [
              SwitchListTile(
                key: const Key('quiet-hours-switch'),
                title: const Text('Activar horas de silencio'),
                subtitle: const Text(
                  'No recibirás notificaciones push durante este horario.',
                ),
                value: _quietHoursEnabled,
                onChanged: _saving
                    ? null
                    : (enabled) => setState(() => _quietHoursEnabled = enabled),
              ),
              if (_quietHoursEnabled) ...[
                const Divider(height: 1),
                ListTile(
                  key: const Key('quiet-hours-start'),
                  leading: const Icon(Icons.bedtime_outlined),
                  title: const Text('Inicio'),
                  trailing: Text(
                    _formatTime(_quietStart),
                    style: AppTheme.mono(
                      Theme.of(context).textTheme.titleMedium,
                    ),
                  ),
                  onTap: _saving ? null : () => _pickTime(isStart: true),
                ),
                const Divider(height: 1),
                ListTile(
                  key: const Key('quiet-hours-end'),
                  leading: const Icon(Icons.wb_sunny_outlined),
                  title: const Text('Fin'),
                  trailing: Text(
                    _formatTime(_quietEnd),
                    style: AppTheme.mono(
                      Theme.of(context).textTheme.titleMedium,
                    ),
                  ),
                  onTap: _saving ? null : () => _pickTime(isStart: false),
                ),
              ],
            ],
          ),
        ),
        const SectionTitle('Alertas por email'),
        Card(
          child: SwitchListTile(
            key: const Key('email-alerts-switch'),
            secondary: const Icon(Icons.mail_outline),
            title: const Text('Recibir alertas por email'),
            subtitle: Text(
              'Te avisamos en ${widget.profile.email ?? 'tu correo'} cuando un '
              'monitor cae, se recupera o su certificado va a caducar. Las '
              'horas de silencio no se aplican al email.',
            ),
            value: _emailAlertsEnabled,
            onChanged: _saving
                ? null
                : (enabled) => setState(() => _emailAlertsEnabled = enabled),
          ),
        ),
        const SizedBox(height: 24),
        FilledButton.icon(
          key: const Key('save-settings-button'),
          onPressed: _saving || !_hasChanges ? null : _save,
          icon: _saving
              ? const SizedBox.square(
                  dimension: 18,
                  child: CircularProgressIndicator(strokeWidth: 2),
                )
              : const Icon(Icons.save_outlined),
          label: const Text('Guardar cambios'),
        ),
        if (!config.demoMode && config.hasEntraConfig) ...[
          const SizedBox(height: 12),
          OutlinedButton.icon(
            key: const Key('sign-out-button'),
            onPressed: _saving || _deleting
                ? null
                : () => ref.read(authStateProvider.notifier).signOut(),
            icon: const Icon(Icons.logout),
            label: const Text('Cerrar sesión'),
          ),
        ],
        const SectionTitle('Privacidad y cuenta'),
        Card(
          child: Column(
            children: [
              ListTile(
                key: const Key('privacy-policy-tile'),
                leading: const Icon(Icons.privacy_tip_outlined),
                title: const Text('Política de privacidad'),
                subtitle: const Text('getyuzuy.com/privacy'),
                trailing: const Icon(Icons.open_in_new, size: 18),
                onTap: () => openLink(context, ref, YuzuyLinks.privacy),
              ),
              const Divider(height: 1),
              ListTile(
                key: const Key('delete-account-button'),
                enabled: !_saving && !_deleting,
                leading: Icon(
                  Icons.delete_forever_outlined,
                  color: Theme.of(context).colorScheme.error,
                ),
                title: Text(
                  _deleting ? 'Eliminando cuenta…' : 'Eliminar cuenta',
                  style: TextStyle(
                    color: Theme.of(context).colorScheme.error,
                    fontWeight: FontWeight.w600,
                  ),
                ),
                subtitle: const Text(
                  'Borra permanentemente tu perfil y datos asociados.',
                ),
                onTap: _confirmDeleteAccount,
              ),
            ],
          ),
        ),
        const SectionTitle('Sobre Yuzuy'),
        Card(
          child: ListTile(
            key: const Key('landing-tile'),
            leading: const Icon(Icons.language),
            title: const Text('Visitar la web de Yuzuy'),
            subtitle: const Text('getyuzuy.com'),
            trailing: const Icon(Icons.open_in_new, size: 18),
            onTap: () => openLink(context, ref, YuzuyLinks.landing),
          ),
        ),
        const SizedBox(height: 24),
        Text(
          'Yuzuy · Versión ${AppConfig.appVersion}',
          key: const Key('app-version-label'),
          textAlign: TextAlign.center,
          style: Theme.of(context).textTheme.bodySmall
              ?.copyWith(color: Theme.of(context).colorScheme.onSurfaceVariant),
        ),
      ],
    );
  }
}

/// Applied and stored on the device at once: it is not part of the profile.
class _ThemeModeSelector extends ConsumerWidget {
  const _ThemeModeSelector();

  @override
  Widget build(BuildContext context, WidgetRef ref) => SizedBox(
    width: double.infinity,
    child: SegmentedButton<ThemeMode>(
      key: const Key('theme-mode-selector'),
      showSelectedIcon: false,
      segments: const [
        ButtonSegment(
          value: ThemeMode.system,
          icon: Icon(Icons.brightness_auto_outlined),
          label: Text('Sistema'),
        ),
        ButtonSegment(
          value: ThemeMode.light,
          icon: Icon(Icons.light_mode_outlined),
          label: Text('Claro'),
        ),
        ButtonSegment(
          value: ThemeMode.dark,
          icon: Icon(Icons.dark_mode_outlined),
          label: Text('Oscuro'),
        ),
      ],
      selected: {ref.watch(themeModeProvider)},
      onSelectionChanged: (selection) =>
          ref.read(themeModeProvider.notifier).select(selection.single),
    ),
  );
}

class _ProfileCard extends StatelessWidget {
  const _ProfileCard({required this.profile, required this.modeBadge});

  final Me profile;
  final String? modeBadge;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final scheme = theme.colorScheme;
    final name = profile.displayName?.trim();
    final email = profile.email?.trim();

    return Card(
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Row(
          children: [
            CircleAvatar(
              backgroundColor: scheme.secondaryContainer,
              foregroundColor: scheme.onSecondaryContainer,
              child: const Icon(Icons.person_outline),
            ),
            const SizedBox(width: 14),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                spacing: 2,
                children: [
                  Text(
                    name == null || name.isEmpty ? 'Usuario' : name,
                    style: theme.textTheme.titleMedium,
                  ),
                  if (email != null && email.isNotEmpty)
                    Text(
                      email,
                      style: theme.textTheme.bodyMedium?.copyWith(
                        color: scheme.onSurfaceVariant,
                      ),
                    ),
                  if (modeBadge case final badge?) ...[
                    const SizedBox(height: 6),
                    DecoratedBox(
                      decoration: ShapeDecoration(
                        color: scheme.secondaryContainer,
                        shape: const StadiumBorder(),
                      ),
                      child: Padding(
                        padding: const EdgeInsets.symmetric(
                          horizontal: 10,
                          vertical: 2,
                        ),
                        child: Text(
                          badge,
                          style: theme.textTheme.labelSmall?.copyWith(
                            color: scheme.onSecondaryContainer,
                          ),
                        ),
                      ),
                    ),
                  ],
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }
}

TimeOfDay? _parseTime(String? hhMm) {
  if (hhMm == null) return null;
  final parts = hhMm.split(':');
  if (parts.length != 2) return null;
  final hour = int.tryParse(parts[0]);
  final minute = int.tryParse(parts[1]);
  if (hour == null || minute == null) return null;
  if (hour < 0 || hour > 23 || minute < 0 || minute > 59) return null;
  return TimeOfDay(hour: hour, minute: minute);
}

String _formatTime(TimeOfDay time) =>
    '${time.hour.toString().padLeft(2, '0')}:'
    '${time.minute.toString().padLeft(2, '0')}';
