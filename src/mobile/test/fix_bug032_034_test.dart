import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:grocery_mobile/core/auth.dart';
import 'package:grocery_mobile/features/cart/cart_provider.dart';
import 'package:grocery_mobile/main.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'cart_flow_test.dart' show prod, addItem;
import 'checkout_flow_test.dart' show pumpWith;
import 'image_fix020_test.dart' as imgt;
import 'support/fakes.dart';

void main() {
  testWidgets(
    'BUG-032: bỏ hết món bị từ chối -> rời Thanh toán, có thông báo',
    (t) async {
      await pumpWith(
        t,
        (_) => json(422, {
          'code': 'PRODUCT_UNAVAILABLE',
          'errors': {
            'productId': ['1'],
          },
        }),
      );
      await t.tap(find.byKey(const Key('pay_transfer')));
      await t.pump();
      await t.tap(find.byKey(const Key('checkout_submit')));
      await t.pumpAndSettle();
      await t.tap(find.byKey(const Key('checkout_dialog_ok')));
      await t.pumpAndSettle();
      expect(find.byKey(const Key('checkout_total')), findsNothing);
      expect(find.byKey(const Key('manual_entry')), findsOneWidget);
      expect(find.byKey(const Key('checkout_cart_empty')), findsOneWidget);
    },
  );

  testWidgets(
    'BUG-033: tạo SP có ảnh rồi Thêm vào giỏ ngay -> dòng giỏ có thumbUrl',
    (t) async {
      var uploaded = false;
      await imgt.pumpApp(t, (o) {
        if (o.path == '/api/products' && o.method == 'GET') {
          return imgt.emptyList();
        }
        if (o.path == '/api/products' && o.method == 'POST') {
          return json(201, {'product': imgt.prod(1), 'warnings': []});
        }
        if (o.path == '/api/products/1/image') {
          uploaded = true;
          return json(200, {'imageUrl': '/i', 'thumbUrl': '/t'});
        }
        if (o.path == '/api/products/lookup') {
          return uploaded
              ? json(200, imgt.prod(1, thumb: '/t'))
              : json(404, {'code': 'NOT_FOUND', 'detail': 'Không tìm thấy'});
        }
        return json(404, {'code': 'NOT_FOUND'});
      }, photo: imgt.FakePhoto(bytes: imgt.png));
      await openSellMode(t);
      await t.tap(find.byKey(const Key('manual_entry')));
      await t.pumpAndSettle();
      await t.enterText(find.byKey(const Key('manual_code')), '8935009922225');
      await t.tap(find.byKey(const Key('manual_find')));
      await t.pumpAndSettle();
      await t.tap(find.byKey(const Key('create_product')));
      await t.pumpAndSettle();
      await imgt.fillForm(t);
      await t.ensureVisible(find.byKey(const Key('more_toggle')));
      await t.tap(find.byKey(const Key('more_toggle')));
      await t.pumpAndSettle();
      await t.ensureVisible(find.byKey(const Key('img_gallery')));
      await t.tap(find.byKey(const Key('img_gallery')));
      await t.pumpAndSettle();
      await t.ensureVisible(find.byKey(const Key('f_save')));
      await t.tap(find.byKey(const Key('f_save')));
      await t.pumpAndSettle();
      await t.tap(find.byKey(const Key('saved_add_cart')));
      await t.pumpAndSettle();
      final c = ProviderScope.containerOf(t.element(find.byType(GroceryApp)));
      expect(c.read(cartProvider).lines.single.thumbUrl, '/t');
    },
  );

  testWidgets(
    'BUG-034: offline mở giỏ -> Thanh toán vô hiệu "Cần kết nối mạng"',
    (t) async {
      SharedPreferences.setMockInitialValues({});
      var down = false;
      final adapter = FakeAdapter((o) {
        final auth = authBody('a', 'r');
        if (down) return json(503, {'code': 'DOWN'});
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
        }
        return json(404, {'code': 'NOT_FOUND'});
      });
      await t.pumpWidget(
        ProviderScope(
          overrides: [
            tokenStoreProvider.overrideWithValue(MemoryTokens('a0', 'r1')),
            apiProvider.overrideWithValue(
              Dio(BaseOptions(baseUrl: 'http://x'))
                ..httpClientAdapter = adapter,
            ),
          ],
          child: const GroceryApp(),
        ),
      );
      await t.pumpAndSettle();
      await openSellMode(t);
      await addItem(t);
      down = true;
      await t.tap(find.byKey(const Key('cart_bar_open')));
      await t.pumpAndSettle();
      expect(find.text('Cần kết nối mạng'), findsWidgets);
      expect(
        t
            .widget<FilledButton>(find.byKey(const Key('cart_checkout')))
            .onPressed,
        isNull,
      );
      await t.pumpWidget(const SizedBox());
    },
  );
}
