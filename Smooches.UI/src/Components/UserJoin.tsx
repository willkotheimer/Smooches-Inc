import LinkUserCard from './Cards/LinkUserCard';
import UserRequest from './Forms/UserRequest';
import Loader from './Loader';
import AppModal from './AppModal';
import { useAppContext } from '../context/AppContext';
import { useLinkCandidates } from '../data/useUserData';

export default function UserJoin() {
  const { joinedUser } = useAppContext();
  const { data: candidates = [], isLoading } = useLinkCandidates();

  if (joinedUser) return <LinkUserCard />;
  if (isLoading) return <Loader />;

  return (
    <AppModal title={'Link User'} buttonLabel={'Link User'}>
      {candidates.length ? (
        <UserRequest usersToConnect={candidates} />
      ) : (
        'There are not any users to connect with'
      )}
    </AppModal>
  );
}
