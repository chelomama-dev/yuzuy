import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:yuzuy/app/app.dart';
import 'package:yuzuy/core/config/app_config.dart';

void main() {
  final config = AppConfig.fromEnvironment();
  runApp(
    ProviderScope(
      child: YuzuyApp(config: config),
    ),
  );
}
