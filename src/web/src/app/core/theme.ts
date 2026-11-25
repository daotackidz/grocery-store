import { definePreset } from '@primeuix/themes';
import Aura from '@primeuix/themes/aura';

// Tokens tông ấm theo docs/03-thiet-ke-ui.md mục 2.1 và 8.1 (chỉ giao diện sáng)
export const AppTheme = definePreset(Aura, {
  primitive: { borderRadius: { none: '0', xs: '2px', sm: '6px', md: '8px', lg: '12px', xl: '16px' } },
  semantic: {
    primary: {
      50: '#FBF1EC', 100: '#F5DDD1', 200: '#EEC4B0', 300: '#E6A68A', 400: '#E29274',
      500: '#D97757', 600: '#B85A3A', 700: '#A24E31', 800: '#843F27', 900: '#66311E', 950: '#3D1C10',
    },
    formField: { paddingX: '0.75rem', paddingY: '0.625rem', borderRadius: '{border.radius.md}' },
    colorScheme: {
      light: {
        surface: {
          0: '#FFFFFF', 50: '#FAF9F5', 100: '#F5F4ED', 200: '#F0EEE6', 300: '#E8E6DC', 400: '#D1CFC5',
          500: '#B0AEA5', 600: '#87867F', 700: '#5E5D59', 800: '#3D3D3A', 900: '#141413', 950: '#141413',
        },
        primary: { color: '#B85A3A', contrastColor: '#FFFFFF', hoverColor: '#A24E31', activeColor: '#843F27' },
        highlight: { background: '#E3DACC', focusBackground: '#E3DACC', color: '#141413', focusColor: '#141413' },
        content: { background: '#FFFFFF', borderColor: 'rgba(31,30,29,0.12)', color: '#141413' },
        text: { color: '#141413', hoverColor: '#141413', mutedColor: '#5E5D59', hoverMutedColor: '#141413' },
      },
    },
  },
});
