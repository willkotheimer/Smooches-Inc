import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { useAPIRequest } from './useAPIRequest';
import { apiRoutes } from './apiRoutes';
import type { UserJoin, UserSummary } from '../types';

/**
 * TRANSITIONAL (phase 1): people you could link with, name + uid only (the API excludes
 * you and never returns emails). Phase 2 replaces this picker with invite codes.
 */
export function useLinkCandidates() {
  const { get } = useAPIRequest();
  return useQuery<UserSummary[]>(['users'], () => get<UserSummary[]>(apiRoutes.users));
}

// The partner link lives in <App> under ['link']; refresh it (and everything partner-scoped).
const invalidateJoins = (queryClient: ReturnType<typeof useQueryClient>) => {
  queryClient.invalidateQueries(['link']);
  queryClient.invalidateQueries(['users']);
  queryClient.invalidateQueries(['services']);
  queryClient.invalidateQueries(['userServices']);
  queryClient.invalidateQueries(['todos']);
  queryClient.invalidateQueries(['reviews']);
};

/** Send a link request to another user. The API records you as the requester. */
export function useCreateUserJoin() {
  const { post } = useAPIRequest();
  const queryClient = useQueryClient();
  return useMutation<UserJoin, Error, string>(
    (user2FBKey) => post<UserJoin>(apiRoutes.userJoins, { user2FBKey }, { successMessage: 'Link request sent.' }),
    { onSuccess: () => invalidateJoins(queryClient) },
  );
}

/** Confirm a link request sent to you (only the invited person can). */
export function useConfirmUserJoin() {
  const { patch } = useAPIRequest();
  const queryClient = useQueryClient();
  return useMutation<unknown, Error, UserJoin>(
    (userJoin) => patch(apiRoutes.userJoin(userJoin.userJoinsKey), { confirm: true }),
    { onSuccess: () => invalidateJoins(queryClient) },
  );
}

/** Reject a request, or unlink. Either person can. */
export function useDeleteUserConnect() {
  const { del } = useAPIRequest();
  const queryClient = useQueryClient();
  return useMutation<unknown, Error, string>((userJoinsKey) => del(apiRoutes.userJoin(userJoinsKey)), {
    onSuccess: () => invalidateJoins(queryClient),
  });
}
