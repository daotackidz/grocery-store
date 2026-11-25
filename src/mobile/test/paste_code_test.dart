import 'package:flutter/material.dart';
import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';

import 'scan_sheet_test.dart' show pumpApp;

void mockClipboard(WidgetTester t, String? text) {
  t.binding.defaultBinaryMessenger.setMockMethodCallHandler(
    SystemChannels.platform,
    (call) async => call.method == 'Clipboard.getData'
        ? (text == null ? null : <String, dynamic>{'text': text})
        : null,
  );
}

void main() {
  testWidgets('Dán mã: clipboard 8934563138164 → tra và mở A07', (t) async {
    await pumpApp(t);
    mockClipboard(t, '  8934563138164 \n');
    await t.tap(find.byKey(const Key('paste_code')));
    await t.pumpAndSettle();
    expect(find.byKey(const Key('add_to_cart')), findsOneWidget);
  });

  testWidgets('Dán mã: clipboard trống → báo, không mở thẻ', (t) async {
    await pumpApp(t);
    mockClipboard(t, null);
    await t.tap(find.byKey(const Key('paste_code')));
    await t.pumpAndSettle();
    expect(find.text('Bộ nhớ tạm trống'), findsOneWidget);
    expect(find.byKey(const Key('add_to_cart')), findsNothing);
  });
}
