import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:grocery_mobile/core/auth.dart';
import 'package:grocery_mobile/main.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'support/fakes.dart';

const _product = {
  'id': 1,
  'code': 'SP000001',
  'barcode': null,
  'name': 'Nuoc suoi 500ml',
  'categoryId': 1,
  'categoryName': 'Do uong',
  'unitId': 1,
  'unitName': 'chai',
  'salePrice': 5000,
  'stockQty': 100,
  'trackStock': true,
  'version': 1,
};

Future<void> pumpA04(WidgetTester t, Size size, double scale) async {
  SharedPreferences.setMockInitialValues({});
  t.view.physicalSize = size;
  t.view.devicePixelRatio = 1;
  t.platformDispatcher.textScaleFactorTestValue = scale;
  addTearDown(t.view.reset);
  addTearDown(t.platformDispatcher.clearTextScaleFactorTestValue);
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
        return json(200, _product);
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

Rect r(WidgetTester t, String key) => t.getRect(find.byKey(Key(key)));

void main() {
  const sizes = [Size(360, 640), Size(360, 760), Size(411, 891)];
  for (final size in sizes) {
    for (final scale in [1.0, 1.3]) {
      testWidgets('A04 ${size.width.toInt()}x${size.height.toInt()} '
          'chữ x$scale: không tràn, các vùng không giao nhau', (t) async {
        await pumpA04(t, size, scale);
        expect(t.takeException(), isNull);
        final frame = r(t, 'scan_frame');
        final hint = r(t, 'scan_hint');
        final actions = r(t, 'scan_actions');
        final bar = r(t, 'cart_bar');
        final rects = [frame, hint, actions, bar];
        for (var i = 0; i < rects.length; i++) {
          expect(rects[i].left >= 0 && rects[i].right <= size.width, isTrue);
          expect(rects[i].top >= 0 && rects[i].bottom <= size.height, isTrue);
          for (var j = i + 1; j < rects.length; j++) {
            expect(rects[i].overlaps(rects[j]), isFalse, reason: '$i giao $j');
          }
        }
        expect(bar.height, 72);
        expect(frame.width, lessThanOrEqualTo(240));
        for (final k in ['manual_entry', 'paste_code', 'pick_image']) {
          expect(r(t, k).overlaps(hint), isFalse, reason: k);
          expect(r(t, k).overlaps(bar), isFalse, reason: k);
        }
      });
    }
  }

  testWidgets('A07 ở 360x640: Thêm vào giỏ nằm trọn trong màn, không cuộn', (
    t,
  ) async {
    await pumpA04(t, const Size(360, 640), 1.0);
    await t.tap(find.byKey(const Key('manual_entry')));
    await t.pumpAndSettle();
    await t.enterText(find.byKey(const Key('manual_code')), 'SP000001');
    await t.tap(find.byKey(const Key('manual_find')));
    await t.pumpAndSettle();
    final add = r(t, 'add_to_cart');
    expect(add.top, greaterThanOrEqualTo(0));
    expect(add.bottom, lessThanOrEqualTo(640));
    final scroll = t.state<ScrollableState>(
      find
          .ancestor(
            of: find.byKey(const Key('add_to_cart')),
            matching: find.byType(Scrollable),
          )
          .first,
    );
    expect(scroll.position.maxScrollExtent, 0);
  });
}
