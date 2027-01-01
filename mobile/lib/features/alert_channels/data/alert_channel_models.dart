import 'package:json_annotation/json_annotation.dart';
import 'package:yuzuy/core/preferences/language_provider.dart';

part 'alert_channel_models.g.dart';

enum AlertChannelKind {
  discord,
  slack,
  webhook,

  /// A kind added to the API after this version of the app.
  unknown;

  static const creatable = [discord, slack, webhook];
}

/// Where a team's alerts are also sent. The URL is a credential, so the API
/// only says its host.
@JsonSerializable(createToJson: false)
class AlertChannel {
  const AlertChannel({
    required this.channelId,
    required this.kind,
    required this.name,
    required this.host,
    required this.lastSentAt,
    required this.lastError,
    required this.isDisabled,
  });

  factory AlertChannel.fromJson(Map<String, dynamic> json) =>
      _$AlertChannelFromJson(json);

  final String channelId;
  @JsonKey(unknownEnumValue: AlertChannelKind.unknown)
  final AlertChannelKind kind;
  final String name;
  final String host;
  final DateTime? lastSentAt;

  /// `HTTP 404` or a code such as `timeout`.
  final String? lastError;
  final bool isDisabled;
}

@JsonSerializable(createFactory: false)
class AlertChannelDraft {
  const AlertChannelDraft({
    required this.kind,
    required this.name,
    required this.url,
    required this.language,
  });

  final AlertChannelKind kind;
  final String name;
  final String url;
  final AppLanguage language;

  Map<String, dynamic> toJson() => _$AlertChannelDraftToJson(this);
}

/// The only response with the signing secret; `null` except for webhooks.
@JsonSerializable(createToJson: false)
class CreatedAlertChannel {
  const CreatedAlertChannel({
    required this.channel,
    required this.signingSecret,
  });

  factory CreatedAlertChannel.fromJson(Map<String, dynamic> json) =>
      _$CreatedAlertChannelFromJson(json);

  final AlertChannel channel;
  final String? signingSecret;
}

@JsonSerializable(createToJson: false)
class AlertChannelTest {
  const AlertChannelTest({required this.delivered, required this.error});

  factory AlertChannelTest.fromJson(Map<String, dynamic> json) =>
      _$AlertChannelTestFromJson(json);

  final bool delivered;
  final String? error;
}
