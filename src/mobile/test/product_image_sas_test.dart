import 'dart:typed_data';

import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:grocery_mobile/core/auth.dart';
import 'package:grocery_mobile/features/offline/offline_state.dart';
import 'package:grocery_mobile/features/products/product_image.dart';
import 'package:image/image.dart' as img;

import 'image_fix020_test.dart' show client;
import 'support/fakes.dart';

const sas = 'https://blob.example/c/p1-thumb.jpg?sp=r&se=2026-11-26T10:00:00Z';
const sas2 = 'https://blob.example/c/p1-thumb.jpg?sp=r&se=2026-11-26T10:10:00Z';
final Uint8List png = Uint8List.fromList(
  img.encodePng(img.Image(width: 4, height: 4)),
);

/// Trong môi trường test mọi `Image.network` đều nhận HTTP 400, dùng làm lỗi 403/hết hạn.
void main() {
  late FakeAdapter adapter;
  late ProviderContainer c;

  Future<void> pump(
    WidgetTester t,
    String? url, {
    int? id = 1,
    bool unavailable = false,
    double size = 48,
    ResponseBody Function(RequestOptions)? handler,
  }) async {
    adapter = FakeAdapter(
      handler ??
          (o) => o.path.endsWith('/image/link')
              ? json(200, {'imageUrl': sas2, 'thumbUrl': sas2})
              : ResponseBody.fromBytes(png, 200),
    );
    c = ProviderContainer(
      overrides: [apiProvider.overrideWithValue(client(adapter))],
    );
    addTearDown(c.dispose);
    await t.pumpWidget(
      UncontrolledProviderScope(
        container: c,
        child: MaterialApp(
          home: Scaffold(
            body: ProductImage(
              url: url,
              productId: id,
              unavailable: unavailable,
              size: size,
            ),
          ),
        ),
      ),
    );
  }

  Future<void> settleNet(WidgetTester t) async {
    await t.runAsync(
      () => Future<void>.delayed(const Duration(milliseconds: 200)),
    );
    for (var i = 0; i < 3; i++) {
      await t.pump(const Duration(milliseconds: 50));
      await t.runAsync(
        () => Future<void>.delayed(const Duration(milliseconds: 50)),
      );
    }
  }

  Future<void> goOffline(bool v) async =>
      c.read(offlineProvider.notifier).setOffline(v);

  testWidgets(
    '(1) offline: Không có ảnh, 0 request, không SnackBar/Dialog; online lại thì ảnh hiện',
    (t) async {
      adapter = FakeAdapter((o) => ResponseBody.fromBytes(png, 200));
      c = ProviderContainer(
        overrides: [apiProvider.overrideWithValue(client(adapter))],
      );
      addTearDown(c.dispose);
      c.read(offlineProvider.notifier).setOffline(true);
      await t.pumpWidget(
        UncontrolledProviderScope(
          container: c,
          child: const MaterialApp(
            home: Scaffold(
              body: ProductImage(
                url: '/api/products/5/image?v=a',
                productId: 5,
              ),
            ),
          ),
        ),
      );
      await t.pump();
      expect(find.text('Không có ảnh'), findsOneWidget);
      expect(adapter.calls, isEmpty);
      expect(find.byType(SnackBar), findsNothing);
      expect(find.byType(AlertDialog), findsNothing);

      await goOffline(false);
      await t.pumpAndSettle();
      expect(find.byKey(const Key('product_image')), findsOneWidget);
      expect(adapter.calls.length, 1);
    },
  );

  testWidgets(
    '(2) lỗi tải link SAS: đúng 1 lần lấy link mới, lỗi lần 2 thì Không có ảnh',
    (t) async {
      await pump(t, sas);
      await settleNet(t);
      await settleNet(t);
      expect(find.text('Không có ảnh'), findsOneWidget);
      expect(
        adapter.calls.where((o) => o.path.endsWith('/image/link')).length,
        1,
      );
    },
  );

  testWidgets('(3) cờ imageUnavailable -> Không có ảnh, 0 request', (t) async {
    await pump(t, null, unavailable: true);
    await t.pump();
    expect(find.text('Không có ảnh'), findsOneWidget);
    expect(adapter.calls, isEmpty);
  });

  testWidgets(
    '(4) Azure: Image.network đúng URL SAS, không qua Dio, ImageCache2 rỗng',
    (t) async {
      ImageCache2.clear();
      await pump(t, sas);
      final w = t.widget<Image>(find.byKey(const Key('product_image')));
      expect((w.image as NetworkImage).url, sas);
      expect(
        adapter.calls.where((o) => o.uri.toString().contains('blob.example')),
        isEmpty,
      );
      expect(ImageCache2.get(sas), isNull);
    },
  );

  testWidgets('(5) ổ đĩa: hiện cùng SP 2 lần -> đúng 1 request Dio', (t) async {
    ImageCache2.clear();
    await pump(t, '/api/products/9/image?v=z');
    await t.pumpAndSettle();
    expect(adapter.calls.length, 1);
    final first = adapter;
    await pump(t, '/api/products/9/image?v=z');
    await t.pumpAndSettle();
    expect(adapter.calls, isEmpty);
    expect(first.calls.length, 1);
    expect(find.byKey(const Key('product_image')), findsOneWidget);
  });

  testWidgets('(6) 404 -> Không có ảnh, 0 lần gọi link mới', (t) async {
    await pump(
      t,
      '/api/products/6/image?v=x',
      handler: (o) => json(404, {'code': 'NOT_FOUND'}),
    );
    await t.pumpAndSettle();
    expect(find.text('Không có ảnh'), findsOneWidget);
    expect(adapter.calls.where((o) => o.path.endsWith('/image/link')), isEmpty);
  });

  testWidgets(
    '(7) chạm ô lớn: online tối đa 1 lần link mới; offline 0 request; không SnackBar/Dialog',
    (t) async {
      await pump(t, null, unavailable: true, size: 160);
      await t.tap(find.byKey(const Key('product_image_retry')));
      await settleNet(t);
      expect(
        adapter.calls.where((o) => o.path.endsWith('/image/link')).length,
        1,
      );
      expect(find.byType(SnackBar), findsNothing);
      expect(find.byType(AlertDialog), findsNothing);

      await pump(t, null, unavailable: true, size: 160);
      await goOffline(true);
      await t.pump();
      expect(find.byKey(const Key('product_image_retry')), findsNothing);
      expect(adapter.calls, isEmpty);
      await goOffline(false);
    },
  );
}
