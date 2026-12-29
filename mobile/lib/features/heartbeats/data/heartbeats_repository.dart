import 'package:yuzuy/core/api/api_client.dart';
import 'package:yuzuy/features/heartbeats/data/heartbeat_models.dart';

abstract interface class HeartbeatsRepository {
  Future<List<HeartbeatSummary>> listHeartbeats(String teamId);

  Future<HeartbeatDetail> getHeartbeat(String teamId, String monitorId);

  Future<HeartbeatDetail> createHeartbeat(String teamId, HeartbeatDraft draft);

  Future<HeartbeatDetail> updateHeartbeat(
    String teamId,
    String monitorId,
    HeartbeatDraft draft,
  );

  Future<HeartbeatDetail> setPaused(
    String teamId,
    String monitorId, {
    required bool isPaused,
  });

  /// Replaces the ping URL: the previous one stops working at once.
  Future<HeartbeatDetail> rotateToken(String teamId, String monitorId);

  Future<void> deleteHeartbeat(String teamId, String monitorId);

  /// Newest first.
  Future<List<HeartbeatEvent>> listEvents(
    String teamId,
    String monitorId, {
    int limit = 50,
  });
}

class HttpHeartbeatsRepository implements HeartbeatsRepository {
  HttpHeartbeatsRepository(this._api);

  final ApiClient _api;

  static String _heartbeats(String teamId) => '/api/teams/$teamId/heartbeats';

  static String _heartbeat(String teamId, String monitorId) =>
      '${_heartbeats(teamId)}/$monitorId';

  @override
  Future<List<HeartbeatSummary>> listHeartbeats(String teamId) async {
    final json = await _api.getJson(_heartbeats(teamId));
    return [
      for (final item in json['heartbeats'] as List<dynamic>)
        HeartbeatSummary.fromJson(item as Map<String, dynamic>),
    ];
  }

  @override
  Future<HeartbeatDetail> getHeartbeat(String teamId, String monitorId) async =>
      HeartbeatDetail.fromJson(
        await _api.getJson(_heartbeat(teamId, monitorId)),
      );

  @override
  Future<HeartbeatDetail> createHeartbeat(
    String teamId,
    HeartbeatDraft draft,
  ) async => HeartbeatDetail.fromJson(
    await _api.postJson(_heartbeats(teamId), body: draft.toJson()),
  );

  @override
  Future<HeartbeatDetail> updateHeartbeat(
    String teamId,
    String monitorId,
    HeartbeatDraft draft,
  ) => _patch(teamId, monitorId, draft.toJson());

  @override
  Future<HeartbeatDetail> setPaused(
    String teamId,
    String monitorId, {
    required bool isPaused,
  }) => _patch(teamId, monitorId, {'isPaused': isPaused});

  Future<HeartbeatDetail> _patch(
    String teamId,
    String monitorId,
    Map<String, Object?> body,
  ) async => HeartbeatDetail.fromJson(
    await _api.patchJson(_heartbeat(teamId, monitorId), body: body),
  );

  @override
  Future<HeartbeatDetail> rotateToken(String teamId, String monitorId) async =>
      HeartbeatDetail.fromJson(
        await _api.postJson('${_heartbeat(teamId, monitorId)}/rotate-token'),
      );

  @override
  Future<void> deleteHeartbeat(String teamId, String monitorId) =>
      _api.delete(_heartbeat(teamId, monitorId));

  @override
  Future<List<HeartbeatEvent>> listEvents(
    String teamId,
    String monitorId, {
    int limit = 50,
  }) async {
    final json = await _api.getJson(
      '${_heartbeat(teamId, monitorId)}/events',
      query: {'limit': limit},
    );
    return [
      for (final item in json['events'] as List<dynamic>)
        HeartbeatEvent.fromJson(item as Map<String, dynamic>),
    ];
  }
}
