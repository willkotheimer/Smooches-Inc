import Card from '../../ui/Card';
import Button from '../../ui/Button';
import { useAppContext } from '../../context/AppContext';
import { useConfirmUserJoin, useDeleteUserConnect } from '../../data/useUserData';

export default function LinkUserCard() {
  const { userKey, partnerName, joinedUser } = useAppContext();
  const confirmUserJoin = useConfirmUserJoin();
  const deleteUserConnect = useDeleteUserConnect();

  if (!joinedUser) return null;

  // Only the invited person (user2) confirms; the requester just waits.
  const pendingForMe = joinedUser.user2FBKey === userKey && !joinedUser.confirm;

  return (
    <Card tone="blue">
      <h3 className="font-bold">
        {partnerName || 'Your partner'}
        <span className="font-normal text-muted">
          {joinedUser.confirm ? ' is connected' : ' is pending…'}
        </span>
      </h3>
      <div className="mt-2 flex items-center gap-2">
        {pendingForMe ? (
          <>
            <Button size="sm" onClick={() => confirmUserJoin.mutate(joinedUser)}>
              <i className="fa-solid fa-check" aria-hidden /> Connect
            </Button>
            <Button variant="ghost" size="sm" onClick={() => deleteUserConnect.mutate(joinedUser.userJoinsKey)}>
              Reject
            </Button>
          </>
        ) : (
          joinedUser.confirm && <span className="text-accent">congrats! 🎉</span>
        )}
      </div>
    </Card>
  );
}
