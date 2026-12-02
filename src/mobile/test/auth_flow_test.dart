import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:grocery_mobile/core/auth.dart';
import 'package:grocery_mobile/main.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'support/fakes.dart';

Map<String, dynamic> store(int id, String name) => {
  'id': id,
  'storeCode': 'TH0$id',
  'name': name,
  'color': id == 1 ? '#D97757' : '#6A9BCC',
  'isActive': true,
};

Future<FakeAdapter> pumpApp(WidgetTester tester) async {
  SharedPreferences.setMockInitialValues({});
  final adapter = FakeAdapter((o) {
    switch (o.path) {
      case '/api/auth/refresh':
        return json(200, authBody('a1', 'r2', role: 'Admin'));
      case '/api/me':
        return json(200, {
          'user': authBody('', '')['user'],
          'currentStoreId': 1,
          'lastStoreId': 1,
          'stores': [store(1, 'Tap hoa A'), store(2, 'Tap hoa B')],
        });
      case '/api/auth/select-store':
        return json(
          200,
          authBody(
            'a2',
            'r3',
            role: 'Admin',
            storeId: 2,
            storeName: 'Tap hoa B',
          ),
        );
      case '/api/auth/logout':
        return ResponseBody.fromString('', 204);
    }
    return json(404, {'code': 'NOT_FOUND'});
  });
  final dio = Dio(BaseOptions(baseUrl: 'http://x'))
    ..httpClientAdapter = adapter;
  await tester.pumpWidget(
    ProviderScope(
      overrides: [
        tokenStoreProvider.overrideWithValue(MemoryTokens('a0', 'r1')),
        apiProvider.overrideWithValue(dio),
      ],
      child: const GroceryApp(),
    ),
  );
  await tester.pumpAndSettle();
  return adapter;
}

void main() {
  testWidgets('FIX-004: đổi cửa hàng xong về tab Sản phẩm của cửa hàng mới', (
    tester,
  ) async {
    await pumpApp(tester);
    expect(find.text('Tap hoa A'), findsOneWidget);

    await tester.tap(find.byKey(const Key('nav_account')));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('account_switch_store')));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('store_tile_2')));
    await tester.pump();
    await tester.tap(find.byKey(const Key('stores_enter')));
    await tester.pumpAndSettle();

    expect(find.byKey(const Key('stores_enter')), findsNothing);
    expect(find.byKey(const Key('product_search')), findsOneWidget);
    expect(
      find.descendant(
        of: find.byKey(const Key('app_bar_store')),
        matching: find.text('Tap hoa B'),
      ),
      findsOneWidget,
    );
    final nav = tester.state<NavigatorState>(find.byType(Navigator).first);
    expect(nav.canPop(), isFalse);
  });

  testWidgets('FIX-005: đăng xuất không báo hết phiên và không gọi /api/me', (
    tester,
  ) async {
    final adapter = await pumpApp(tester);
    await tester.tap(find.byKey(const Key('nav_account')));
    await tester.pumpAndSettle();
    adapter.calls.clear();

    await tester.drag(find.byType(ListView).first, const Offset(0, -400));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('account_logout')));
    await tester.pumpAndSettle();

    expect(find.byKey(const Key('login_submit')), findsOneWidget);
    expect(find.byKey(const Key('login_notice')), findsNothing);
    final paths = adapter.calls.map((c) => c.path).toList();
    expect(paths, contains('/api/auth/logout'));
    expect(
      paths.skipWhile((p) => p != '/api/auth/logout'),
      isNot(contains('/api/me')),
    );
    expect(paths, isNot(contains('/api/me')));
  });
}
