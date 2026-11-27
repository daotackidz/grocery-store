import 'package:dio/dio.dart';
import 'package:flutter/material.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:grocery_mobile/core/auth.dart';
import 'package:grocery_mobile/core/remember_store.dart';
import 'package:grocery_mobile/features/auth/login_screen.dart';
import 'package:shared_preferences/shared_preferences.dart';

import 'support/fakes.dart';

class MemoryRemember implements RememberStore {
  String? user, pass;
  bool on = false;
  @override
  Future<bool> isOn() async => on;
  @override
  Future<RememberedLogin?> read() async =>
      on && user != null ? RememberedLogin(user!, pass ?? '') : null;
  @override
  Future<void> save(String u, String p) async {
    on = true;
    user = u;
    pass = p;
  }

  @override
  Future<void> clear() async {
    on = false;
    user = null;
    pass = null;
  }

  @override
  Future<void> clearPassword() async => pass = null;
  @override
  Future<void> updatePassword(String p) async {
    if (on) pass = p;
  }
}

Future<ProviderContainer> pumpLogin(
  WidgetTester tester,
  MemoryRemember store,
  ResponseBody Function(RequestOptions) handler,
) async {
  SharedPreferences.setMockInitialValues({});
  final dio = Dio()..httpClientAdapter = FakeAdapter(handler);
  final container = ProviderContainer(
    overrides: [
      tokenStoreProvider.overrideWithValue(MemoryTokens(null, null)),
      rememberStoreProvider.overrideWithValue(store),
      apiProvider.overrideWithValue(dio),
    ],
  );
  addTearDown(container.dispose);
  await tester.pumpWidget(
    UncontrolledProviderScope(
      container: container,
      child: const MaterialApp(home: LoginScreen()),
    ),
  );
  await tester.pumpAndSettle();
  return container;
}

String _text(WidgetTester t, String key) =>
    t.widget<TextField>(find.byKey(Key(key))).controller!.text;

void main() {
  ResponseBody ok(RequestOptions o) => json(200, authBody('a', 'r'));

  testWidgets('có dữ liệu ghi nhớ thì tự điền và tick sẵn', (tester) async {
    final s = MemoryRemember()
      ..on = true
      ..user = 'an'
      ..pass = 'secret1';
    await pumpLogin(tester, s, ok);
    expect(_text(tester, 'login_username'), 'an');
    expect(_text(tester, 'login_password'), 'secret1');
    expect(
      tester
          .widget<Checkbox>(find.descendant(
              of: find.byKey(const Key('login_remember')),
              matching: find.byType(Checkbox)))
          .value,
      true,
    );
  });

  testWidgets('đăng nhập thành công: tick thì lưu', (tester) async {
    final s = MemoryRemember();
    await pumpLogin(tester, s, ok);
    await tester.enterText(find.byKey(const Key('login_username')), 'an');
    await tester.enterText(find.byKey(const Key('login_password')), 'pw1');
    await tester.tap(find.byKey(const Key('login_remember')));
    await tester.tap(find.byKey(const Key('login_submit')));
    await tester.pumpAndSettle();
    expect(s.on, true);
    expect(s.user, 'an');
    expect(s.pass, 'pw1');
  });

  testWidgets('đăng nhập thành công: bỏ tick thì xóa', (tester) async {
    final s = MemoryRemember()
      ..on = true
      ..user = 'an'
      ..pass = 'secret1';
    await pumpLogin(tester, s, ok);
    await tester.tap(find.byKey(const Key('login_remember')));
    await tester.tap(find.byKey(const Key('login_submit')));
    await tester.pumpAndSettle();
    expect(s.on, false);
    expect(s.user, isNull);
    expect(s.pass, isNull);
  });

  testWidgets('AUTH_INVALID khi tự điền thì xóa mật khẩu, giữ tên', (
    tester,
  ) async {
    final s = MemoryRemember()
      ..on = true
      ..user = 'an'
      ..pass = 'cu';
    await pumpLogin(
      tester,
      s,
      (o) => json(401, {
        'status': 401,
        'code': 'AUTH_INVALID',
        'detail': 'Sai tên đăng nhập hoặc mật khẩu.',
      }),
    );
    await tester.tap(find.byKey(const Key('login_submit')));
    await tester.pumpAndSettle();
    expect(s.pass, isNull);
    expect(s.user, 'an');
    expect(_text(tester, 'login_password'), '');
    expect(_text(tester, 'login_username'), 'an');
  });

  test(
    'đổi mật khẩu thành công cập nhật mật khẩu đã nhớ khi đang bật',
    () async {
      SharedPreferences.setMockInitialValues({});
      final s = MemoryRemember()
        ..on = true
        ..user = 'an'
        ..pass = 'cu';
      final dio = Dio()
        ..httpClientAdapter = FakeAdapter(
          (o) => json(200, authBody('a2', 'r2')),
        );
      final c = ProviderContainer(
        overrides: [
          tokenStoreProvider.overrideWithValue(MemoryTokens(null, null)),
          rememberStoreProvider.overrideWithValue(s),
          apiProvider.overrideWithValue(dio),
        ],
      );
      addTearDown(c.dispose);
      await c.read(authProvider.notifier).changePassword('cu', 'moi', 'moi');
      expect(s.pass, 'moi');
    },
  );
}
