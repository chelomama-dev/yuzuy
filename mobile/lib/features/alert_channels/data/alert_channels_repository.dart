import 'package:yuzuy/core/api/api_client.dart';
import 'package:yuzuy/features/alert_channels/data/alert_channel_models.dart';

/// Changes need a team admin. Failures throw `ApiException`.
abstract interface class AlertChannelsRepository {
  Future<List<AlertChannel>> listChannels(String teamId);

  Future<CreatedAlertChannel> createChannel(
    String teamId,
    AlertChannelDraft draft,
  );

  /// Sends a test message. One that arrives turns a disabled channel back on.
  Future<AlertChannelTest> testChannel(String teamId, String channelId);

  Future<void> deleteChannel(String teamId, String channelId);
}

class HttpAlertChannelsRepository implements AlertChannelsRepository {
  HttpAlertChannelsRepository(this._api);

  final ApiClient _api;

  static String _channels(String teamId) => '/api/teams/$teamId/alert-channels';

  @override
  Future<List<AlertChannel>> listChannels(String teamId) async {
    final json = await _api.getJson(_channels(teamId));
    return [
      for (final item in json['channels'] as List<dynamic>)
        AlertChannel.fromJson(item as Map<String, dynamic>),
    ];
  }

  @override
  Future<CreatedAlertChannel> createChannel(
    String teamId,
    AlertChannelDraft draft,
  ) async => CreatedAlertChannel.fromJson(
    await _api.postJson(_channels(teamId), body: draft.toJson()),
  );

  @override
  Future<AlertChannelTest> testChannel(String teamId, String channelId) async =>
      AlertChannelTest.fromJson(
        await _api.postJson('${_channels(teamId)}/$channelId/test'),
      );

  @override
  Future<void> deleteChannel(String teamId, String channelId) =>
      _api.delete('${_channels(teamId)}/$channelId');
}
