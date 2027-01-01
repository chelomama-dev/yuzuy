import 'package:yuzuy/features/alert_channels/data/alert_channel_models.dart';
import 'package:yuzuy/l10n/app_localizations.dart';

String channelKindLabel(AlertChannelKind kind) => switch (kind) {
  AlertChannelKind.discord => 'Discord',
  AlertChannelKind.slack => 'Slack',
  AlertChannelKind.webhook => 'Webhook',
  AlertChannelKind.unknown => '—',
};

/// `HTTP 404` reads the same in any language; the rest are codes
/// (`ChannelErrors` in the API).
String channelErrorLabel(AppLocalizations l10n, String? error) =>
    switch (error) {
      'blocked_address' => l10n.channelErrorBlockedAddress,
      'timeout' => l10n.channelErrorTimeout,
      'tls' => l10n.channelErrorTls,
      'unreadable' => l10n.channelErrorUnreadable,
      null || 'connection' => l10n.channelErrorConnection,
      final other => other,
    };
