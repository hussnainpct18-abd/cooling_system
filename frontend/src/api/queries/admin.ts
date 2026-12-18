import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { toast } from 'sonner';
import { apiFetch } from '../client';
import { queryKeys } from '../queryKeys';
import type { AlertRule, CreateUserRequest, UpdateAlertRuleRequest, UpdateUserRequest, User } from '../types';

/** GET /api/alert-rules (Administrator only). */
export function useAlertRules(enabled = true) {
  return useQuery({
    queryKey: queryKeys.alertRules,
    queryFn: ({ signal }) => apiFetch<AlertRule[]>('/api/alert-rules', { signal }),
    enabled,
  });
}

export function useUpdateAlertRule(code: string) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (body: UpdateAlertRuleRequest) =>
      apiFetch<AlertRule>(`/api/alert-rules/${encodeURIComponent(code)}`, { method: 'PUT', body }),
    onSuccess: (rule) => {
      toast.success(`${rule.name} saved`, { description: 'Applies from the next evaluation.' });
      void queryClient.invalidateQueries({ queryKey: queryKeys.alertRules });
    },
  });
}

/** GET /api/users (Administrator only). The response never contains a password or a hash. */
export function useUsers(enabled = true) {
  return useQuery({
    queryKey: queryKeys.users,
    queryFn: ({ signal }) => apiFetch<User[]>('/api/users', { signal }),
    enabled,
  });
}

export function useCreateUser() {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (body: CreateUserRequest) => apiFetch<User>('/api/users', { method: 'POST', body }),
    onSuccess: (user) => {
      toast.success(`User ${user.username} created`);
      void queryClient.invalidateQueries({ queryKey: queryKeys.users });
    },
  });
}

export function useUpdateUser(id: number) {
  const queryClient = useQueryClient();
  return useMutation({
    mutationFn: (body: UpdateUserRequest) => apiFetch<User>(`/api/users/${id}`, { method: 'PUT', body }),
    onSuccess: (user) => {
      toast.success(`User ${user.username} saved`);
      void queryClient.invalidateQueries({ queryKey: queryKeys.users });
      void queryClient.invalidateQueries({ queryKey: queryKeys.roomsAll }); // operator assignments
    },
  });
}

export function useResetPassword(id: number) {
  return useMutation({
    mutationFn: (newPassword: string) =>
      apiFetch<void>(`/api/users/${id}/reset-password`, { method: 'POST', body: { newPassword } }),
    onSuccess: () => toast.success('Password changed'),
  });
}
