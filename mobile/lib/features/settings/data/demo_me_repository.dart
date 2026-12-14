import 'package:yuzuy/core/api/api_exception.dart';
import 'package:yuzuy/core/demo/demo_ids.dart';
import 'package:yuzuy/features/settings/data/me_repository.dart';
import 'package:yuzuy/features/teams/data/fake_teams_repository.dart';
import 'package:yuzuy/features/teams/data/team_models.dart';

/// In-memory preferences store for `--dart-define=DEMO=true`.
class DemoMeRepository implements MeRepository {
  DemoMeRepository({this.teamsRepository, this.latency = Duration.zero});

  final FakeTeamsRepository? teamsRepository;
  final Duration latency;

  static final _hhMmPattern = RegExp(r'^([01]\d|2[0-3]):[0-5]\d$');

  Future<void> _delay() async {
    if (latency > Duration.zero) await Future<void>.delayed(latency);
  }

  @override
  Future<Me> updateMe(MePreferencesPatch patch) async {
    await _delay();
    final json = patch.toJson();
    final tz = patch.timeZone?.trim();
    if (tz != null && tz.isEmpty) {
      throw const ApiException(
        statusCode: 400,
        errors: {
          'timeZone': ['Time zone is required.'],
        },
      );
    }
    if (patch.language case final language?
        when language != 'en' && language != 'es') {
      throw const ApiException(
        statusCode: 400,
        errors: {
          'language': ['Language must be en or es.'],
        },
      );
    }

    final withQuietHours = json.containsKey('quietHoursStart');
    final start = patch.quietHoursStart;
    final end = patch.quietHoursEnd;
    final bothNull = start == null && end == null;
    final bothValid =
        start != null &&
        end != null &&
        _hhMmPattern.hasMatch(start) &&
        _hhMmPattern.hasMatch(end);
    if (withQuietHours && !bothNull && !bothValid) {
      throw const ApiException(
        statusCode: 400,
        errors: {
          'quietHours': [
            'Both quietHoursStart and quietHoursEnd must be HH:mm or null.',
          ],
        },
      );
    }

    final teams = teamsRepository;
    if (teams != null) {
      teams.setPreferences(
        timeZone: tz,
        language: patch.language,
        quietHours: withQuietHours ? (start: start, end: end) : null,
        emailAlertsEnabled: patch.emailAlertsEnabled,
      );
      return teams.getMe();
    }

    return Me(
      userId: DemoIds.me,
      displayName: 'Ada Lovelace',
      email: 'ada@getyuzuy.com',
      timeZone: tz ?? 'Europe/Madrid',
      quietHoursStart: start,
      quietHoursEnd: end,
      teams: const [],
      invitations: const [],
      emailAlertsEnabled: patch.emailAlertsEnabled ?? true,
      language: patch.language,
    );
  }

  @override
  Future<void> deleteMe() => _delay();
}
