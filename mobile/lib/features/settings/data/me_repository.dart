import 'package:yuzuy/features/teams/data/team_models.dart';

/// Request body of `PATCH /api/me`. Fields left out keep their value.
class MePreferencesPatch {
  /// The Settings form: time zone, quiet hours and email alerts together.
  const MePreferencesPatch({
    required String this.timeZone,
    required this.quietHoursStart,
    required this.quietHoursEnd,
    this.emailAlertsEnabled,
  }) : language = null,
       _withQuietHours = true;

  /// Only the given fields, e.g. the language or the device time zone.
  const MePreferencesPatch.only({this.language, this.timeZone})
    : quietHoursStart = null,
      quietHoursEnd = null,
      emailAlertsEnabled = null,
      _withQuietHours = false;

  final String? timeZone;
  final String? language;
  final String? quietHoursStart;
  final String? quietHoursEnd;
  final bool? emailAlertsEnabled;

  /// Quiet hours are sent even when null, which turns them off.
  final bool _withQuietHours;

  Map<String, Object?> toJson() => {
    'timeZone': ?timeZone,
    'language': ?language,
    if (_withQuietHours) ...{
      'quietHoursStart': quietHoursStart,
      'quietHoursEnd': quietHoursEnd,
    },
    'emailAlertsEnabled': ?emailAlertsEnabled,
  };
}

/// Personal profile preferences (`PATCH /api/me`) and account deletion
/// (`DELETE /api/me`). Failures throw `ApiException`.
abstract interface class MeRepository {
  Future<Me> updateMe(MePreferencesPatch patch);

  Future<void> deleteMe();
}
