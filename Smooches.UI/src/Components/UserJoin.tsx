import LinkUserCard from './Cards/LinkUserCard';
import Card from '../ui/Card';
import { useAppContext } from '../context/AppContext';

/**
 * Your partner link. Creating one in the app is paused until phase 2's invite codes:
 * the old "pick a user" dropdown exposed every user, so it was removed. Until then a
 * couple is linked by hand (Smooches.UI/sql/manual-link-partners.sql).
 */
export default function UserJoin() {
  const { joinedUser } = useAppContext();

  if (joinedUser) return <LinkUserCard />;

  return (
    <Card tone="blue">
      <h3 className="font-bold">Not linked yet</h3>
      <p className="mt-1 text-sm text-muted">
        Linking with your partner by invite code is coming soon. For now, ask the Smooches admin to
        link your accounts. You&apos;ll both see each other&apos;s services as soon as it&apos;s done.
      </p>
    </Card>
  );
}
