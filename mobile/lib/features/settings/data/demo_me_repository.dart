import 'package:yuzuy/core/api/api_exception.dart';
import 'package:yuzuy/core/demo/demo_ids.dart';
import 'package:yuzuy/features/settings/data/me_repository.dart';
import 'package:yuzuy/features/teams/data/fake_teams_repository.dart';
import 'package:yuzuy/features/teams/data/team_models.dart';

/// In-memory preferences store for `--dart-define=DEMO=true`.
class DemoMeRepository implements MeRepository {
  DemoMeRepository({
    this.teamsRepository,
    this.latency = Duration.zero,
  });

  final FakeTeamsRepository? teamsRepository;
  final Duration latency;

  static final _hhMmPattern = RegExp(r'^([01]\d|2[0-3]):[0-5]\d$');

  Future<void> _delay() async {
    if (latency > Duration.zero) await Future<void>.delayed(latency);
  }

  @override
  Future<Me> updateMe(MePreferencesPatch patch) async {
    await _delay();
    final tz = patch.timeZone.trim();
    if (tz.isEmpty) {
      throw const ApiException(
        statusCode: 400,
        errors: {
          'timeZone': ['Time zone is required.'],
        },
      );
    }

    final start = patch.quietHoursStart;
    final end = patch.quietHoursEnd;
    final bothNull = start == null && end == null;
    final bothValid =
        start != null &&
        end != null &&
        _hhMmPattern.hasMatch(start) &&
        _hhMmPattern.hasMatch(end);
    if (!bothNull && !bothValid) {
      throw const ApiException(
        statusCode: 400,
        errors: {
          'quietHours': ['Both quietHoursStart and quietHoursEnd must be HH:mm or null.'],
        },
      );
    }

    final teams = teamsRepository;
    if (teams != null) {
      teams.setPreferences(
        timeZone: tz,
        quietHoursStart: start,
        quietHoursEnd: end,
        emailAlertsEnabled: patch.emailAlertsEnabled,
      );
      return teams.getMe();
    }

    return Me(
      userId: DemoIds.me,
      displayName: 'Ada Lovelace',
      email: 'ada@getyuzuy.com',
      timeZone: tz,
      quietHoursStart: start,
      quietHoursEnd: end,
      teams: const [],
      invitations: const [],
      emailAlertsEnabled: patch.emailAlertsEnabled ?? true,
    );
  }

  @override
  Future<void> deleteMe() => _delay();
}
