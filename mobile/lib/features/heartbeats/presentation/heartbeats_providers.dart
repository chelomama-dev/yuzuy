import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:yuzuy/core/providers.dart';
import 'package:yuzuy/features/heartbeats/data/fake_heartbeats_repository.dart';
import 'package:yuzuy/features/heartbeats/data/heartbeat_models.dart';
import 'package:yuzuy/features/heartbeats/data/heartbeats_repository.dart';
import 'package:yuzuy/features/monitors/presentation/monitors_providers.dart';

final heartbeatsRepositoryProvider = Provider<HeartbeatsRepository>(
  (ref) => ref.watch(appConfigProvider).demoMode
      ? FakeHeartbeatsRepository(latency: demoLatency)
      : HttpHeartbeatsRepository(ref.watch(apiClientProvider)),
);

final heartbeatsProvider = FutureProvider.autoDispose
    .family<List<HeartbeatSummary>, String>(
      (ref, teamId) =>
          ref.watch(heartbeatsRepositoryProvider).listHeartbeats(teamId),
    );

final heartbeatDetailProvider = FutureProvider.autoDispose
    .family<HeartbeatDetail, MonitorKey>(
      (ref, key) => ref
          .watch(heartbeatsRepositoryProvider)
          .getHeartbeat(key.teamId, key.monitorId),
    );

final heartbeatEventsProvider = FutureProvider.autoDispose
    .family<List<HeartbeatEvent>, MonitorKey>(
      (ref, key) => ref
          .watch(heartbeatsRepositoryProvider)
          .listEvents(key.teamId, key.monitorId, limit: historyLength),
    );

final heartbeatActionsProvider = Provider<HeartbeatActions>(
  HeartbeatActions.new,
);

/// Writes, followed by the refresh of whatever they made stale.
class HeartbeatActions {
  HeartbeatActions(this._ref);

  final Ref _ref;

  HeartbeatsRepository get _repository =>
      _ref.read(heartbeatsRepositoryProvider);

  Future<HeartbeatDetail> create(String teamId, HeartbeatDraft draft) async {
    final heartbeat = await _repository.createHeartbeat(teamId, draft);
    _invalidateLists(teamId);
    return heartbeat;
  }

  Future<void> update(MonitorKey key, HeartbeatDraft draft) async {
    await _repository.updateHeartbeat(key.teamId, key.monitorId, draft);
    _ref.invalidate(heartbeatDetailProvider(key));
    _invalidateLists(key.teamId);
  }

  Future<void> setPaused(MonitorKey key, {required bool isPaused}) async {
    await _repository.setPaused(key.teamId, key.monitorId, isPaused: isPaused);
    _ref.invalidate(heartbeatDetailProvider(key));
    _invalidateLists(key.teamId);
  }

  Future<void> rotateToken(MonitorKey key) async {
    await _repository.rotateToken(key.teamId, key.monitorId);
    _ref.invalidate(heartbeatDetailProvider(key));
  }

  Future<void> delete(MonitorKey key) async {
    await _repository.deleteHeartbeat(key.teamId, key.monitorId);
    _invalidateLists(key.teamId);
  }

  void _invalidateLists(String teamId) {
    _ref
      ..invalidate(heartbeatsProvider(teamId))
      ..invalidate(projectsProvider(teamId));
  }
}
