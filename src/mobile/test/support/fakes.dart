import 'dart:convert';
import 'dart:typed_data';

import 'package:dio/dio.dart';
import 'package:flutter/widgets.dart';
import 'package:flutter_test/flutter_test.dart';

import 'package:grocery_mobile/core/token_store.dart';

class MemoryTokens implements TokenStore {
  String? access, refresh;
  MemoryTokens(this.access, this.refresh);
  @override
  Future<String?> readAccess() async => access;
  @override
  Future<String?> readRefresh() async => refresh;
  @override
  Future<void> save(String a, String r) async {
    access = a;
    refresh = r;
  }

  @override
  Future<void> clear() async {
    access = null;
    refresh = null;
  }
}

class FakeAdapter implements HttpClientAdapter {
  FakeAdapter(this.handler);
  final ResponseBody Function(RequestOptions) handler;
  final calls = <RequestOptions>[];

  @override
  Future<ResponseBody> fetch(
    RequestOptions options,
    Stream<Uint8List>? requestStream,
    Future<void>? cancelFuture,
  ) async {
    calls.add(options);
    return handler(options);
  }

  @override
  void close({bool force = false}) {}
}

ResponseBody json(int status, Object body) => ResponseBody.fromString(
  jsonEncode(body),
  status,
  headers: {
    Headers.contentTypeHeader: ['application/json'],
  },
);

Map<String, dynamic> authBody(
  String access,
  String refresh, {
  int storeId = 1,
  String storeName = 'Tap hoa A',
  String role = 'Staff',
  bool canManage = false,
}) => {
  'accessToken': access,
  'refreshToken': refresh,
  'expiresIn': 900,
  'requiresStoreSelection': false,
  'user': {
    'id': 1,
    'username': 'a',
    'fullName': 'A',
    'role': role,
    'canManageProducts': canManage,
    'mustChangePassword': false,
  },
  'store': {
    'id': storeId,
    'storeCode': 'TH0$storeId',
    'name': storeName,
    'color': '#D97757',
    'isActive': true,
  },
};

class AsyncAdapter implements HttpClientAdapter {
  AsyncAdapter(this.handler);
  final Future<ResponseBody> Function(RequestOptions) handler;

  @override
  Future<ResponseBody> fetch(
    RequestOptions options,
    Stream<Uint8List>? requestStream,
    Future<void>? cancelFuture,
  ) => handler(options);

  @override
  void close({bool force = false}) {}
}

/// App mở ở tab Sản phẩm, chế độ quét mặc định là Tra giá: chuyển sang bán hàng.
Future<void> openSellMode(WidgetTester t) async {
  await t.tap(find.byKey(const Key('nav_sell')));
  await t.pumpAndSettle();
  await t.tap(
    find.descendant(
      of: find.byKey(const Key('mode_toggle')),
      matching: find.text('Bán hàng'),
    ),
  );
  await t.pumpAndSettle();
}
