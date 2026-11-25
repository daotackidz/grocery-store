import { formatVnd, formatVnDateTime, VndPipe, VnTimePipe } from './format';

describe('formatVnd', () => {
  it('định dạng dấu chấm nghìn và hậu tố đ', () => {
    expect(formatVnd(25000)).toBe('25.000 đ');
    expect(formatVnd(1234000)).toBe('1.234.000 đ');
    expect(formatVnd('0')).toBe('0 đ');
    expect(formatVnd(999)).toBe('999 đ');
  });
  it('làm tròn và xử lý số âm, rỗng', () => {
    expect(formatVnd(1500.4)).toBe('1.500 đ');
    expect(formatVnd(-12000)).toBe('-12.000 đ');
    expect(formatVnd(null)).toBe('');
  });
  it('pipe gọi cùng hàm', () => {
    expect(new VndPipe().transform(5000)).toBe('5.000 đ');
  });
});

describe('formatVnDateTime', () => {
  it('đổi UTC sang giờ Việt Nam', () => {
    expect(formatVnDateTime('2026-11-23T03:15:00Z')).toBe('23/11/2026 10:15');
  });
  it('qua ngày khi cộng 7 giờ', () => {
    expect(formatVnDateTime('2026-12-31T18:30:00Z')).toBe('01/01/2027 01:30');
  });
  it('giá trị rỗng/sai trả chuỗi rỗng', () => {
    expect(formatVnDateTime(null)).toBe('');
    expect(formatVnDateTime('abc')).toBe('');
    expect(new VnTimePipe().transform('2026-11-23T03:15:00Z')).toBe('23/11/2026 10:15');
  });
});
