import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:grocery_mobile/core/api_client.dart';
import 'package:grocery_mobile/core/models.dart';
import 'package:grocery_mobile/core/theme.dart';
import 'package:grocery_mobile/features/cart/cart_provider.dart';
import 'package:grocery_mobile/features/scan/result_sheet.dart';
import 'package:grocery_mobile/features/scan/scan_logic.dart';

Product prod(int id, {num? amount, String? scaleCode, num price = 90000}) =>
    Product(
      id: id,
      code: 'SP$id',
      barcode: null,
      name: 'Thit heo',
      categoryId: 1,
      categoryName: 'c',
      unitId: 1,
      unitName: 'kg',
      salePrice: price,
      costPrice: null,
      stockQty: 0,
      trackStock: false,
      version: 1,
      scaleCode: scaleCode,
      scaleAmount: amount,
    );

Future<void> pumpSheet(
  WidgetTester t,
  LookupResult r, {
  bool priceOnly = false,
  void Function(int)? onAdd,
}) => t.pumpWidget(
  ProviderScope(
    child: MaterialApp(
      theme: buildAppTheme(),
      home: Scaffold(
        body: ResultSheet(
          result: r,
          priceOnly: priceOnly,
          canCreate: true,
          onAdd: onAdd,
        ),
      ),
    ),
  ),
);

void main() {
  test('2 tem cung SP -> 2 dong, tong 75.000, khong cong don', () {
    var l = addScaleLine([], prod(1, amount: 45000), '2000123450001');
    l = addScaleLine(l, prod(1, amount: 30000), '2000123430006');
    expect(l.length, 2);
    expect(cartTotal(l), 75000);
    expect(l.every((x) => x.isScale && x.qty == 1), isTrue);
    expect(l[0].lineId, isNot(l[1].lineId));
  });

  test('+/- va gia moi khong anh huong dong can', () {
    final n = addScaleLine([], prod(1, amount: 45000), '2000123450001');
    final l = addToLines(n, prod(1, price: 90000), 2);
    expect(l.length, 2);
    expect(l.first.qty, 1);
  });

  testWidgets('A07g: thanh tien theo tem, nhan Hang can, them gio x1', (
    t,
  ) async {
    int? added;
    await pumpSheet(
      t,
      LookupResult(LookupKind.found, product: prod(1, amount: 45000)),
      onAdd: (q) => added = q,
    );
    expect(find.text('Thành tiền theo tem: 45.000 đ'), findsOneWidget);
    expect(find.text('Hàng cân'), findsOneWidget);
    expect(find.byKey(const Key('qty_plus')), findsNothing);
    await t.tap(find.byKey(const Key('add_to_cart')));
    expect(added, 1);
  });

  testWidgets('SP hang can tim theo ten: nut vo hieu Quet tem can', (t) async {
    await pumpSheet(
      t,
      LookupResult(LookupKind.found, product: prod(1, scaleCode: '12345')),
    );
    expect(find.text('Quét tem cân'), findsOneWidget);
    final b = t.widget<FilledButton>(find.byKey(const Key('add_to_cart')));
    expect(b.onPressed, isNull);
  });

  for (final c in {
    'SCALE_INVALID': 'Mã cân không hợp lệ',
    'SCALE_ZERO_PRICE': 'Tem cân có giá 0',
    'SCALE_PRODUCT_NOT_FOUND': 'Không tìm thấy hàng cân mã 12345',
  }.entries) {
    testWidgets('loi tem can ${c.key}: khoi do, khong co nut tao', (t) async {
      final r = lookupErrorResult(ApiException(c.value, code: c.key));
      await pumpSheet(t, r);
      expect(find.text(c.value), findsOneWidget);
      expect(find.byKey(const Key('create_product')), findsNothing);
      expect(find.byKey(const Key('attach_existing')), findsNothing);
      expect(find.byKey(const Key('result_retry')), findsNothing);
    });
  }
}
