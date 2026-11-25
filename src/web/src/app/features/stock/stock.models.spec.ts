import { deltaText, movementLabel } from './stock.models';

describe('stock.models', () => {
  it('deltaText thêm dấu + cho số dương', () => {
    expect(deltaText(5)).toBe('+5');
    expect(deltaText(-3)).toBe('-3');
    expect(deltaText(0)).toBe('0');
  });
  it('movementLabel trả nhãn tiếng Việt', () => {
    expect(movementLabel('SaleCancel')).toBe('Hủy hóa đơn');
    expect(movementLabel('X')).toBe('X');
  });
});
