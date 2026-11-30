import 'package:flutter_test/flutter_test.dart';
import 'package:yuzuy/app/app.dart';
import 'package:yuzuy/core/config/app_config.dart';

void main() {
  testWidgets('renders Yuzuy shell in Spanish', (tester) async {
    await tester.pumpWidget(
      const YuzuyApp(
        config: AppConfig(
          apiBaseUrl: 'http://10.0.2.2:5080',
          demoMode: true,
        ),
      ),
    );

    expect(find.text('Yuzuy'), findsOneWidget);
    expect(find.text('Modo demostración activo'), findsOneWidget);
  });
}
