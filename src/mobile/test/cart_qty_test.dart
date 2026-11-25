import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';

import 'cart_flow_test.dart' show pumpApp, addItem;

Future<void> openCart(WidgetTester t) async {
  await pumpApp(t);
  await addItem(t);
  await t.tap(find.byKey(const Key('cart_bar_open')));
  await t.pumpAndSettle();
}

Future<void> enterQty(WidgetTester t, String v) async {
  await t.enterText(find.byKey(const Key('qty_1')), v);
  await t.testTextInput.receiveAction(TextInputAction.done);
  await t.pumpAndSettle();
}

void main() {
  testWidgets('BUG-017: bam + roi - lien tiep 20 lan khong loi, 1 hop xoa', (
    t,
  ) async {
    await openCart(t);
    for (var i = 0; i < 20; i++) {
      await t.tap(find.byKey(const Key('plus_1')));
      await t.tap(find.byKey(const Key('minus_1')));
    }
    await t.pumpAndSettle();
    expect(t.takeException(), isNull);
    expect(find.byKey(const Key('remove_dialog')), findsOneWidget);
    await t.tap(find.byKey(const Key('remove_cancel')));
    await t.pumpAndSettle();
    expect(find.byKey(const Key('remove_dialog')), findsNothing);
    expect(t.takeException(), isNull);
  });

  testWidgets('BUG-018: nhap 5 cap nhat thanh tien va tong', (t) async {
    await openCart(t);
    await enterQty(t, '5');
    expect(find.text('25.000 đ'), findsWidgets);
    expect(find.text('Tổng: 25.000 đ'), findsOneWidget);
  });

  testWidgets('BUG-018: nhap 10000 bao loi, giu SL cu', (t) async {
    await openCart(t);
    await enterQty(t, '10000');
    expect(find.byKey(const Key('qty_error')), findsOneWidget);
    expect(find.text('Tổng: 5.000 đ'), findsOneWidget);
    expect(
      t
          .widget<TextField>(
            find.descendant(
              of: find.byKey(const Key('qty_1')),
              matching: find.byType(TextField),
            ),
          )
          .controller!
          .text,
      '1',
    );
  });

  testWidgets('BUG-018: nhap 0 hoac rong hoi xoa, Huy ve SL cu', (t) async {
    await openCart(t);
    for (final v in ['0', '']) {
      await enterQty(t, v);
      expect(find.byKey(const Key('remove_dialog')), findsOneWidget);
      await t.tap(find.byKey(const Key('remove_cancel')));
      await t.pumpAndSettle();
      expect(
        t
            .widget<TextField>(
              find.descendant(
                of: find.byKey(const Key('qty_1')),
                matching: find.byType(TextField),
              ),
            )
            .controller!
            .text,
        '1',
      );
    }
    await enterQty(t, '0');
    await t.tap(find.byKey(const Key('remove_confirm')));
    await t.pumpAndSettle();
    expect(find.byKey(const Key('cart_empty')), findsOneWidget);
  });
}
