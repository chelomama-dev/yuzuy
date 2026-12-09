import 'package:yuzuy/features/teams/data/team_models.dart';

/// Request body of `PATCH /api/me`.
class MePreferencesPatch {
  const MePreferencesPatch({
    required this.timeZone,
    required this.quietHoursStart,
    required this.quietHoursEnd,
    this.emailAlertsEnabled,
  });

  final String timeZone;
  final String? quietHoursStart;
  final String? quietHoursEnd;

  /// Left out of the body when null, which keeps the current value.
  final bool? emailAlertsEnabled;

  Map<String, Object?> toJson() => {
    'timeZone': timeZone,
    'quietHoursStart': quietHoursStart,
    'quietHoursEnd': quietHoursEnd,
    if (emailAlertsEnabled != null) 'emailAlertsEnabled': emailAlertsEnabled,
  };
}

/// Personal profile preferences (`PATCH /api/me`) and account deletion
/// (`DELETE /api/me`). Failures throw `ApiException`.
abstract interface class MeRepository {
  Future<Me> updateMe(MePreferencesPatch patch);

  Future<void> deleteMe();
}
