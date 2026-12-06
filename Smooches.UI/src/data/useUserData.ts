import { useMutation, useQueryClient } from '@tanstack/react-query';
import { useAPIRequest } from './useAPIRequest';
import { apiRoutes } from './apiRoutes';
import type { UserJoin } from '../types';

// The partner link lives in <App> under ['link']; refresh it (and everything partner-scoped).
const invalidateJoins = (queryClient: ReturnType<typeof useQueryClient>) => {
  queryClient.invalidateQueries(['link']);
  queryClient.invalidateQueries(['services']);
  queryClient.invalidateQueries(['userServices']);
  queryClient.invalidateQueries(['todos']);
  queryClient.invalidateQueries(['reviews']);
};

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
