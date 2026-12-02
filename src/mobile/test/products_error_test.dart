import 'dart:async';

import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:grocery_mobile/core/auth.dart';
import 'package:grocery_mobile/main.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'support/fakes.dart';

const offline = 'Không kết nối được máy chủ';

Map<String, dynamic> row() => {
  'id': 7,
  'code': 'SP000007',
  'barcode': null,
  'name': 'Mi goi',
  'categoryId': 1,
  'categoryName': 'Do an',
  'unitId': 1,
  'unitName': 'goi',
  'salePrice': 4500,
  'stockQty': 10,
  'trackStock': true,
  'version': 1,
};

/// [products] xử lý riêng `/api/products`; các đường dẫn khác trả mặc định.
Future<void> pumpProductsTab(
  WidgetTester tester,
  Future<ResponseBody> Function(RequestOptions) products,
) async {
  SharedPreferences.setMockInitialValues({});
  final adapter = AsyncAdapter((o) async {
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
      case '/api/products':
        return products(o);
      case '/api/categories':
        return json(200, {'items': []});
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
  // Tab Sản phẩm mở ngay khi vào app; request treo nên không dùng pumpAndSettle
  for (var i = 0; i < 5; i++) {
    await tester.pump(const Duration(milliseconds: 50));
  }
}

DioException connectionError(RequestOptions o) =>
    DioException.connectionError(requestOptions: o, reason: 'down');

ResponseBody okList() => json(200, {
  'items': [row()],
  'page': 1,
  'pageSize': 20,
  'totalItems': 1,
  'totalPages': 1,
});

void main() {
  testWidgets('A11: lỗi kết nối thì hiện thông báo + Thử lại, hết spinner', (
    t,
  ) async {
    await pumpProductsTab(t, (o) async => throw connectionError(o));
    await t.pumpAndSettle();
    expect(find.text(offline), findsOneWidget);
    expect(find.byKey(const Key('products_retry')), findsOneWidget);
    expect(find.byType(CircularProgressIndicator), findsNothing);
  });

  testWidgets('A11: lỗi 5xx cũng hiện thông báo mất kết nối', (t) async {
    await pumpProductsTab(
      t,
      (o) async => json(500, {'code': 'INTERNAL', 'detail': 'Lỗi hệ thống'}),
    );
    await t.pumpAndSettle();
    expect(find.text(offline), findsOneWidget);
    expect(find.byType(CircularProgressIndicator), findsNothing);
  });

  testWidgets('A11: request treo thì sau timeout hiện thông báo', (t) async {
    await pumpProductsTab(t, (o) => Completer<ResponseBody>().future);
    await t.pump();
    await t.pump(const Duration(seconds: 1));
    expect(find.byType(CircularProgressIndicator), findsWidgets);
    await t.pump(const Duration(seconds: 21));
    expect(find.text(offline), findsOneWidget);
    expect(find.byType(CircularProgressIndicator), findsNothing);
  });

  testWidgets('A11: bấm Thử lại khi API trả 200 thì hiện danh sách', (t) async {
    var up = false;
    await pumpProductsTab(t, (o) async {
      if (!up) throw connectionError(o);
      return okList();
    });
    await t.pumpAndSettle();
    expect(find.text(offline), findsOneWidget);
    up = true;
    await t.tap(find.byKey(const Key('products_retry')));
    await t.pumpAndSettle();
    expect(find.byKey(const Key('product_row_7')), findsOneWidget);
    expect(find.text(offline), findsNothing);
  });

  testWidgets('A11: gõ tiếp thì hủy request cũ', (t) async {
    final tokens = <RequestOptions>[];
    await pumpProductsTab(t, (o) {
      tokens.add(o);
      return o.queryParameters['search'] == 'mi'
          ? Completer<ResponseBody>().future
          : Future.value(okList());
    });
    await t.pumpAndSettle();
    await t.enterText(find.byKey(const Key('product_search')), 'mi');
    await t.pump(const Duration(milliseconds: 500));
    await t.enterText(find.byKey(const Key('product_search')), 'mic');
    await t.pump(const Duration(milliseconds: 500));
    await t.pumpAndSettle();
    final stale = tokens.firstWhere((o) => o.queryParameters['search'] == 'mi');
    expect(stale.cancelToken?.isCancelled, isTrue);
    expect(find.byKey(const Key('product_row_7')), findsOneWidget);
  });
}
