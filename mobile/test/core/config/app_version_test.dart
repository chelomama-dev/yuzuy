import 'dart:io';

import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/core/config/app_config.dart';

void main() {
  test('the version shown in the app matches the pubspec (AAB) version', () {
    final pubspec = File('pubspec.yaml').readAsStringSync();
    final match = RegExp(
      r'^version:\s*([^\s+]+)',
      multiLine: true,
    ).firstMatch(pubspec);

    expect(match, isNotNull, reason: 'pubspec.yaml has no version');
    expect(
      AppConfig.appVersion,
      match!.group(1),
      reason:
          'Bump AppConfig.appVersion together with the pubspec version so the '
          'app shows the same version as the AAB on Google Play.',
    );
  });
}
