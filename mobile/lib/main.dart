import 'package:material_ui/material_ui.dart';
import 'package:intl/date_symbol_data_local.dart';
import 'package:yuzuy/app/app.dart';
import 'package:yuzuy/core/config/app_config.dart';
import 'package:yuzuy/core/preferences/local_preferences.dart';

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  await initializeDateFormatting('es_ES');
  final preferences = await SharedLocalPreferences.load();
  runApp(
    YuzuyScope(
      config: AppConfig.fromEnvironment(),
      overrides: [localPreferencesProvider.overrideWithValue(preferences)],
      child: const YuzuyApp(),
    ),
  );
}
