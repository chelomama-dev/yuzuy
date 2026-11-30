import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:yuzuy/features/teams/presentation/teams_providers.dart';

/// Project chosen in the filter chips; `null` shows every monitor.
final projectFilterProvider = NotifierProvider<ProjectFilterNotifier, String?>(
  ProjectFilterNotifier.new,
);

class ProjectFilterNotifier extends Notifier<String?> {
  @override
  String? build() {
    // A filter only makes sense within its team.
    ref.watch(activeTeamProvider.select((team) => team?.teamId));
    return null;
  }

  void select(String? projectId) => state = projectId;
}
