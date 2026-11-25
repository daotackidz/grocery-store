export type Role = 'SuperAdmin' | 'Admin' | 'Staff';

export interface StoreInfo {
  id: number;
  storeCode: string;
  name: string;
  color: string;
  isActive: boolean;
}

export interface UserInfo {
  id: number;
  username: string;
  fullName: string;
  email: string;
  role: Role;
  canManageProducts: boolean;
  mustChangePassword: boolean;
}

export interface AuthResponse {
  accessToken: string;
  refreshToken: string;
  expiresIn: number;
  requiresStoreSelection: boolean;
  user: UserInfo;
  store: StoreInfo | null;
}

export interface MeResponse {
  user: UserInfo;
  currentStoreId: number | null;
  lastStoreId: number | null;
  stores: (StoreInfo & { address?: string | null })[];
}

export interface ApiProblem {
  status: number;
  code?: string;
  detail?: string;
  errors?: Record<string, string[]>;
}

export const STORE_COLORS = ['#D97757', '#6A9BCC', '#788C5D', '#C46686', '#2E9191', '#6B4D9E'];
