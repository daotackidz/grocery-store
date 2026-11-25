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

  testWidgets(
    'A07/A08: thêm vào giỏ chọn số lượng, giỏ cộng dồn và tổng tiền',
    (t) async {
      final adapter = FakeAdapter((o) {
        if (o.path == '/api/auth/refresh') return json(200, authBody('a', 'r'));
        if (o.path == '/api/products/lookup') {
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
            'stockQty': 2,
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

      for (var i = 0; i < 2; i++) {
        await t.tap(find.byKey(const Key('manual_entry')));
        await t.pumpAndSettle();
        await t.enterText(find.byKey(const Key('manual_code')), 'SP000001');
        await t.tap(find.byKey(const Key('manual_find')));
        await t.pumpAndSettle();
        await t.tap(find.byKey(const Key('qty_plus')));
        await t.pump();
        await t.ensureVisible(find.byKey(const Key('add_to_cart')));
        await t.pump();
        await t.tap(find.byKey(const Key('add_to_cart')));
        await t.pumpAndSettle();
        await t.pump(const Duration(seconds: 2));
        await t.pumpAndSettle();
      }
      expect(find.text('1 món'), findsOneWidget);

      await t.tap(find.byKey(const Key('cart_bar_open')));
      await t.pumpAndSettle();
      expect(find.byKey(const Key('cart_total')), findsOneWidget);
      expect(find.text('Tổng: 20.000 đ'), findsOneWidget);
      expect(find.text('Tồn còn 2'), findsOneWidget);
    },
  );
}
