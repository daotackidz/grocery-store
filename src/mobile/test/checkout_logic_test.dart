import 'package:flutter_test/flutter_test.dart';
import 'package:grocery_mobile/features/checkout/checkout_api.dart';
import 'package:grocery_mobile/features/checkout/checkout_logic.dart';

void main() {
  test('tien thua va du tien', () {
    expect(changeFor(29000, 50000), 21000);
    expect(changeFor(29000, 29000), 0);
    expect(changeFor(29000, 20000), -9000);
    expect(cashEnough(29000, 29000), isTrue);
    expect(cashEnough(29000, 28000), isFalse);
    expect(cashEnough(29000, null), isFalse);
  });

  test('goi y tien chan', () {
    expect(cashSuggestions(29000), [29000, 50000, 100000, 200000, 500000]);
    expect(cashSuggestions(50000), [50000, 100000, 200000, 500000]);
    expect(cashSuggestions(600000), [600000]);
  });

  test('giu client_request_id khi thu lai, doi sau reset', () {
    var n = 0;
    final h = RequestIdHolder(() => 'id${++n}');
    expect(h.current, 'id1');
    expect(h.current, 'id1');
    h.reset();
    expect(h.current, 'id2');
  });

  test('newRequestId dung dinh dang uuid v4', () {
    expect(
      newRequestId(),
      matches(
        RegExp(
          r'^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$',
        ),
      ),
    );
  });

  test('parse loi PRICE_CHANGED va PRODUCT_UNAVAILABLE', () {
    final c = parsePriceChanges({
      'priceChanges': [
        {'productId': 1, 'oldPrice': 5000, 'newPrice': 6000},
      ],
    });
    expect(c.single.newPrice, 6000);
    expect(parseUnavailableIds(['12', '15']), {12, 15});
    expect(parseUnavailableIds(null), isEmpty);
  });
}
