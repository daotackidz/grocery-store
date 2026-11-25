import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:grocery_mobile/core/auth.dart';
import 'package:grocery_mobile/main.dart';
import 'package:integration_test/integration_test.dart';

import '../test/support/fakes.dart';

void main() {
  IntegrationTestWidgetsFlutterBinding.ensureInitialized();

  testWidgets('A05/A07: nhập mã tra sản phẩm, tem cửa hàng khác báo lỗi', (
    t,
  ) async {
    final adapter = FakeAdapter((o) {
      if (o.path == '/api/auth/refresh') return json(200, authBody('a', 'r'));
      if (o.path == '/api/products/lookup') {
        final q = o.queryParameters['q'] as String;
        if (q.startsWith('TH02')) {
          return json(422, {
            'code': 'LABEL_OTHER_STORE',
            'detail': 'Tem này thuộc cửa hàng khác (TH02).',
            'errors': {
              'storeCode': ['TH02'],
            },
          });
        }
        return json(200, {
          'id': 1,
          'code': 'SP000001',
          'barcode': null,
          'name': 'Nước suối 500ml',
          'categoryId': 1,
          'categoryName': 'Đồ uống',
          'unitId': 1,
          'unitName': 'chai',
          'salePrice': 5000,
          'stockQty': 100,
          'trackStock': true,
          'version': 1,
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

    await t.tap(find.byKey(const Key('manual_entry')));
    await t.pumpAndSettle();
    await t.tap(find.byKey(const Key('manual_find')));
    await t.pumpAndSettle();
    expect(find.text('Vui lòng nhập mã hoặc tên'), findsOneWidget);

    await t.enterText(find.byKey(const Key('manual_code')), 'th01:sp000001');
    await t.tap(find.byKey(const Key('manual_find')));
    await t.pumpAndSettle();
    expect(find.text('Nước suối 500ml'), findsOneWidget);
    expect(find.text('5.000 đ'), findsOneWidget);
    Navigator.of(t.element(find.byKey(const Key('add_to_cart')))).pop();
    await t.pumpAndSettle();

    await t.tap(find.byKey(const Key('manual_entry')));
    await t.pumpAndSettle();
    await t.enterText(find.byKey(const Key('manual_code')), 'TH02:SP000001');
    await t.tap(find.byKey(const Key('manual_find')));
    await t.pumpAndSettle();
    expect(find.text('Tem này thuộc cửa hàng khác (TH02)'), findsOneWidget);
  });
}
