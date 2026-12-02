import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:grocery_mobile/core/auth.dart';
import 'package:grocery_mobile/main.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'support/fakes.dart';

Map<String, dynamic> prod() => {
  'id': 1,
  'code': 'SP000001',
  'barcode': null,
  'name': 'Nuoc suoi',
  'categoryId': 1,
  'categoryName': 'Do uong',
  'unitId': 1,
  'unitName': 'chai',
  'salePrice': 5000,
  'stockQty': 2,
  'trackStock': true,
  'version': 1,
};

Future<void> pumpApp(WidgetTester t) async {
  SharedPreferences.setMockInitialValues({});
  final adapter = FakeAdapter((o) {
    final auth = authBody('a', 'r');
    switch (o.path) {
      case '/api/auth/refresh':
        return json(200, auth);
      case '/api/me':
        return json(200, {
          'user': auth['user'],
          'currentStoreId': 1,
          'lastStoreId': 1,
          'stores': [auth['store']],
        });
      case '/api/products/lookup':
        return json(200, prod());
      case '/api/auth/logout':
        return json(204, {});
    }
    return json(404, {'code': 'NOT_FOUND'});
  });
  final dio = Dio(BaseOptions(baseUrl: 'http://x'))
    ..httpClientAdapter = adapter;
  await t.pumpWidget(
    ProviderScope(
      overrides: [
        tokenStoreProvider.overrideWithValue(MemoryTokens('a0', 'r1')),
        apiProvider.overrideWithValue(dio),
      ],
      child: const GroceryApp(),
    ),
  );
  await t.pumpAndSettle();
  await openSellMode(t);
}

Future<void> addItem(WidgetTester t, {int plus = 0}) async {
  await t.tap(find.byKey(const Key('manual_entry')));
  await t.pumpAndSettle();
  await t.enterText(find.byKey(const Key('manual_code')), 'SP000001');
  await t.tap(find.byKey(const Key('manual_find')));
  await t.pumpAndSettle();
  for (var i = 0; i < plus; i++) {
    await t.tap(find.byKey(const Key('qty_plus')));
    await t.pump();
  }
  await t.ensureVisible(find.byKey(const Key('add_to_cart')));
  await t.pump();
  await t.tap(find.byKey(const Key('add_to_cart')));
  await t.pumpAndSettle();
  await t.pump(const Duration(seconds: 2));
  await t.pumpAndSettle();
}

void main() {
  testWidgets('them vao gio chon so luong, giao tren thanh tong tien', (
    t,
  ) async {
    await pumpApp(t);
    await addItem(t, plus: 2);
    expect(find.text('1 món'), findsOneWidget);
    expect(find.textContaining('15.000'), findsWidgets);
    await addItem(t);
    await t.tap(find.byKey(const Key('cart_bar_open')));
    await t.pumpAndSettle();
    expect(find.byKey(const Key('qty_1')), findsOneWidget);
    expect(find.text('4'), findsOneWidget);
    expect(find.byKey(const Key('stock_warn_1')), findsOneWidget);
    expect(find.text('Tồn còn 2'), findsOneWidget);
  });

  testWidgets('TC-UC03-3: dang xuat co gio thi canh bao, huy giu gio', (
    t,
  ) async {
    await pumpApp(t);
    await addItem(t);
    await t.tap(find.byKey(const Key('nav_account')));
    await t.pumpAndSettle();
    await t.drag(find.byType(ListView).first, const Offset(0, -400));
    await t.pumpAndSettle();
    await t.tap(find.byKey(const Key('account_logout')));
    await t.pumpAndSettle();
    expect(find.text('Giỏ hàng sẽ bị xóa'), findsOneWidget);
    await t.tap(find.byKey(const Key('cart_discard_cancel')));
    await t.pumpAndSettle();
    expect(find.byKey(const Key('account_logout')), findsOneWidget);
    await t.tap(find.byKey(const Key('nav_sell')));
    await t.pumpAndSettle();
    expect(find.text('1 món'), findsOneWidget);

    await t.tap(find.byKey(const Key('nav_account')));
    await t.pumpAndSettle();
    await t.drag(find.byType(ListView).first, const Offset(0, -400));
    await t.pumpAndSettle();
    await t.tap(find.byKey(const Key('account_logout')));
    await t.pumpAndSettle();
    await t.tap(find.byKey(const Key('cart_discard_ok')));
    await t.pumpAndSettle();
    expect(find.byKey(const Key('account_logout')), findsNothing);
    final p = await SharedPreferences.getInstance();
    expect(p.getString('cart_v1'), isNull);
  });
}
