import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:grocery_mobile/core/auth.dart';
import 'package:grocery_mobile/main.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'support/fakes.dart';

Map<String, dynamic> prod(int id, String name) => {
  'id': id,
  'code': 'SP00000$id',
  'barcode': null,
  'name': name,
  'categoryId': 1,
  'categoryName': 'Do uong',
  'unitId': 1,
  'unitName': 'chai',
  'salePrice': 5000,
  'stockQty': 100,
  'trackStock': true,
  'version': 1,
};

Future<FakeAdapter> pumpApp(
  WidgetTester t, {
  required bool lookupFound,
  required int searchCount,
}) async {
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
        return lookupFound
            ? json(200, prod(1, 'Nuoc suoi'))
            : json(404, {'code': 'NOT_FOUND'});
      case '/api/products':
        return json(200, {
          'items': [
            for (var i = 1; i <= searchCount; i++) prod(i, 'Nuoc suoi $i'),
          ],
          'page': 1,
          'pageSize': 20,
          'totalItems': searchCount,
          'totalPages': 1,
        });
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
  adapter.calls.clear(); // bỏ request tải danh sách của tab Sản phẩm
  await t.tap(find.byKey(const Key('manual_entry')));
  await t.pumpAndSettle();
  return adapter;
}

Future<void> find_(WidgetTester t, String text) async {
  await t.enterText(find.byKey(const Key('manual_code')), text);
  await t.tap(find.byKey(const Key('manual_find')));
  await t.pumpAndSettle();
}

void main() {
  testWidgets('A05: lookup 200 -> A07, không gọi search; mã gửi nguyên vẹn', (
    t,
  ) async {
    final a = await pumpApp(t, lookupFound: true, searchCount: 0);
    await find_(t, '  TH01:SP000001 ');
    expect(find.byKey(const Key('add_to_cart')), findsOneWidget);
    final lookups = a.calls.where((c) => c.path == '/api/products/lookup');
    expect(lookups.single.queryParameters['q'], 'TH01:SP000001');
    expect(a.calls.where((c) => c.path == '/api/products'), isEmpty);
  });

  testWidgets('A05: lookup 404 + search 3 -> danh sách, chạm dòng -> A07', (
    t,
  ) async {
    await pumpApp(t, lookupFound: false, searchCount: 3);
    await find_(t, 'nuoc suoi');
    expect(find.byKey(const Key('manual_results')), findsOneWidget);
    expect(find.byKey(const Key('result_1')), findsOneWidget);
    expect(find.byKey(const Key('result_2')), findsOneWidget);
    expect(find.byKey(const Key('result_3')), findsOneWidget);
    await t.tap(find.byKey(const Key('result_2')));
    await t.pumpAndSettle();
    expect(find.byKey(const Key('add_to_cart')), findsOneWidget);
    expect(find.text('Nuoc suoi 2'), findsWidgets);
  });

  testWidgets('A05: lookup 404 + search 1 -> mở thẳng A07', (t) async {
    await pumpApp(t, lookupFound: false, searchCount: 1);
    await find_(t, 'nuoc');
    expect(find.byKey(const Key('add_to_cart')), findsOneWidget);
  });

  testWidgets('A05: lookup 404 + search 0 -> không tìm thấy', (t) async {
    await pumpApp(t, lookupFound: false, searchCount: 0);
    await find_(t, 'zzz');
    expect(find.text('Không tìm thấy sản phẩm'), findsOneWidget);
    expect(find.byKey(const Key('add_to_cart')), findsNothing);
  });

  testWidgets('A05: ô trống báo lỗi, ô nhập giữ chữ thường', (t) async {
    await pumpApp(t, lookupFound: false, searchCount: 0);
    await find_(t, '   ');
    expect(find.text('Vui lòng nhập mã hoặc tên'), findsOneWidget);
    await t.enterText(find.byKey(const Key('manual_code')), 'abc');
    final f = t.widget<TextField>(find.byKey(const Key('manual_code')));
    expect(f.textCapitalization, TextCapitalization.none);
    expect(f.controller!.text, 'abc');
  });
}
