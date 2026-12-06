// API endpoint strings (relative to VITE_API_BASE_URL). Records are addressed by
// their per-entity key (e.g. `servicesKey`). The API scopes every list to you and
// your partner from your access token; a `uid` filter only narrows within that.
export const apiRoutes = {
  services: '/services',
  service: (key: string) => `/services/${key}`,
  servicesByUid: (uid: string) => `/services?uid=${uid}`,

  todos: '/todos',
  todo: (key: string) => `/todos/${key}`,
  todosByUid: (uid: string) => `/todos?uid=${uid}`,

  reviews: '/reviews',
  review: (key: string) => `/reviews/${key}`,

  users: '/users', // transitional link-candidate list (phase 2 removes it)

  userJoins: '/userjoins',
  userJoin: (key: string) => `/userjoins/${key}`,
};
