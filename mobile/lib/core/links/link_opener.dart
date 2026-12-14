/// Opens Yuzuy's public web pages outside the app.
library;

import 'package:flutter/services.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:material_ui/material_ui.dart';
import 'package:url_launcher/url_launcher.dart';
import 'package:yuzuy/core/widgets/state_views.dart';
import 'package:yuzuy/l10n/l10n.dart';

/// Public pages of getyuzuy.com linked from the app.
abstract final class YuzuyLinks {
  static final landing = Uri.parse('https://getyuzuy.com/');
  static final privacy = Uri.parse('https://getyuzuy.com/privacy');
}

/// Opens a URL in the system browser. Returns `false` when it can't.
abstract interface class LinkOpener {
  Future<bool> open(Uri url);
}

class UrlLauncherLinkOpener implements LinkOpener {
  const UrlLauncherLinkOpener();

  @override
  Future<bool> open(Uri url) async {
    try {
      return await launchUrl(url, mode: LaunchMode.externalApplication);
    } on Object {
      return false;
    }
  }
}

final linkOpenerProvider = Provider<LinkOpener>(
  (ref) => const UrlLauncherLinkOpener(),
);

/// Opens [url] in the browser, or copies it and says so when no browser can.
Future<void> openLink(BuildContext context, WidgetRef ref, Uri url) async {
  final opened = await ref.read(linkOpenerProvider).open(url);
  if (opened || !context.mounted) return;
  await Clipboard.setData(ClipboardData(text: url.toString()));
  if (context.mounted) {
    showMessage(context, context.l10n.browserFailed(url.toString()));
  }
}
