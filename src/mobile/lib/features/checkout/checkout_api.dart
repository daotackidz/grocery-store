import 'dart:async';

import 'package:dio/dio.dart';
import 'package:flutter_riverpod/flutter_riverpod.dart';

import '../../core/api_client.dart';
import '../../core/auth.dart';
import '../cart/cart_provider.dart';
import '../products/product_api.dart';

class Invoice {
  Invoice({
    required this.id,
    required this.invoiceNo,
    required this.paymentMethod,
    required this.totalAmount,
    required this.cashReceived,
    required this.changeAmount,
  });

  final int id;
  final String invoiceNo, paymentMethod;
  final num totalAmount, cashReceived, changeAmount;

  factory Invoice.fromJson(Map<String, dynamic> j) => Invoice(
    id: (j['id'] as num).toInt(),
    invoiceNo: j['invoiceNo'] as String,
    paymentMethod: j['paymentMethod'] as String,
    totalAmount: j['totalAmount'] as num,
    cashReceived: j['cashReceived'] as num,
    changeAmount: j['changeAmount'] as num,
  );
}

class PriceChange {
  PriceChange(this.productId, this.oldPrice, this.newPrice);
  final int productId;
  final num oldPrice, newPrice;
}

List<PriceChange> parsePriceChanges(Map<String, dynamic>? details) => [
  for (final c in (details?['priceChanges'] as List? ?? []))
    PriceChange(
      ((c as Map)['productId'] as num).toInt(),
      c['oldPrice'] as num,
      c['newPrice'] as num,
    ),
];

/// `errors.productId` là mảng chuỗi id sản phẩm, vd ["12","15"].
Set<int> parseUnavailableIds(List<String>? ids) => {
  for (final s in ids ?? const <String>[])
    if (int.tryParse(s.trim()) != null) int.parse(s.trim()),
};

class InvoiceApi {
  InvoiceApi(this._dio);
  final Dio _dio;

  Future<Invoice> create({
    required String clientRequestId,
    required bool cash,
    num? cashReceived,
    required List<CartLine> lines,
  }) async {
    try {
      final res = await _dio
          .post<Map<String, dynamic>>(
            '/api/invoices',
            data: {
              'clientRequestId': clientRequestId,
              'paymentMethod': cash ? 'Cash' : 'Transfer',
              if (cash) 'cashReceived': cashReceived,
              'items': [
                for (final l in lines)
                  if (l.isScale)
                    {'scaleBarcode': l.scaleBarcode}
                  else
                    {
                      'productId': l.productId,
                      'quantity': l.qty,
                      'unitPrice': l.price.round(),
                    },
              ],
            },
          )
          .timeout(const Duration(seconds: 20));
      return Invoice.fromJson(res.data!);
    } catch (e) {
      throw e is TimeoutException
          ? ApiException(networkMessage, code: 'NETWORK')
          : ApiException.from(e);
    }
  }
}

final invoiceApiProvider = Provider<InvoiceApi>(
  (ref) => InvoiceApi(ref.watch(apiProvider)),
);
