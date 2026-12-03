// Role names. Must match ShopSphere.Domain.Common.Roles on the backend.
export const ROLES = {
  SuperAdmin: 'SuperAdmin',
  Admin: 'Admin',
  SupportAgent: 'SupportAgent',
  Customer: 'Customer',
} as const;

export const ALL_ROLES = [ROLES.SuperAdmin, ROLES.Admin, ROLES.SupportAgent, ROLES.Customer];

// Roles that can open the admin area.
export const STAFF_ROLES = [ROLES.SuperAdmin, ROLES.Admin, ROLES.SupportAgent];

// Roles that can manage products and categories (same as the backend "AdminOnly" policy).
export const ADMIN_ROLES = [ROLES.SuperAdmin, ROLES.Admin];

export interface UserProfile {
  id: number;
  email: string;
  firstName: string;
  lastName: string;
  phoneNumber: string | null;
  roles: string[];
}

// JSON returned by login / register / refresh.
// The refresh token is NOT here: it is in an HttpOnly cookie that JavaScript cannot read.
export interface AuthResponse {
  accessToken: string;
  accessTokenExpiresAt: string;
  user: UserProfile;
}

export interface LoginRequest {
  email: string;
  password: string;
}

export interface RegisterRequest {
  firstName: string;
  lastName: string;
  email: string;
  password: string;
}

export interface ResetPasswordRequest {
  email: string;
  token: string;
  newPassword: string;
}

export interface UpdateProfileRequest {
  firstName: string;
  lastName: string;
  phoneNumber: string | null;
}

export interface ChangePasswordRequest {
  currentPassword: string;
  newPassword: string;
}
