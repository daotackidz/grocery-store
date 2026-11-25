import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:grocery_mobile/main.dart';
import 'package:integration_test/integration_test.dart';

void main() {
  IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  testWidgets('A01: đăng nhập thiếu dữ liệu báo lỗi, hiện/ẩn mật khẩu', (
    tester,
  ) async {
    await tester.pumpWidget(const ProviderScope(child: GroceryApp()));
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('login_submit')), findsOneWidget);

    await tester.tap(find.byKey(const Key('login_submit')));
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('login_error')), findsOneWidget);

    await tester.tap(find.byKey(const Key('login_toggle_password')));
    await tester.pump();
  });
}
