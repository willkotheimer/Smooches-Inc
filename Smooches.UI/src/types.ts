// Shared data models (originally derived from the Firebase export).
// `uid` is the cross-entity join key: the user's Entra object id (oid). Accounts
// created before Entra keep their Firebase uid until their first Entra sign-in,
// when the API relinks it. Each record's own id is exposed as `<entity>Key`
// (e.g. `servicesKey`).

export interface User {
  usersKey: string;
  uid: string;
  name: string;
  email: string;
  image: string;
  lastSignInTime: string;
}

export interface Service {
  servicesKey: string;
  uid: string;
  name: string;
  description: string;
  offerDescription: string;
  active?: boolean; // offered to the partner when true
  source?: 'custom' | 'preset'; // custom = user-created (deletable)
}

export interface ToDo {
  todosKey: string;
  uid: string;
  taskId: string;
  requesterId: string;
  requestedTime: string;
  completedTime: string;
  reviewId: string;
  status: string;
  hidden?: boolean;
}

export interface Review {
  reviewsKey: string;
  uid: string;
  serviceid: string;
  toDoid: string;
  reviewStars: string;
  reviewText: string;
  // Legacy data mixes epoch-millis numbers and human-readable date strings.
  dateTime: string | number;
}

export interface UserJoin {
  userJoinsKey: string;
  user1FBKey: string;
  user2FBKey: string;
  confirm: boolean;
}

/** What anyone else may know about a user: never their email. */
export interface UserSummary {
  uid: string;
  name: string | null;
}

/** GET /api/me/link: the caller's pending or confirmed partner link. */
export interface LinkView {
  join: UserJoin | null;
  partner: UserSummary | null;
}
