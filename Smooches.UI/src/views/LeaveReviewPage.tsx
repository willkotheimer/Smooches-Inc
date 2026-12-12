import { useMemo } from 'react';
import { useQueryClient } from '@tanstack/react-query';
import ReviewTaskCard from '../Components/Cards/ReviewTaskCard';
import Loader from '../Components/Loader';
import SectionHeading from '../ui/SectionHeading';
import YourPreviousReviews from '../Components/YourPreviousReviews';
import TheirPreviousReviews from '../Components/TheirPreviousReviews';
import { useAppContext } from '../context/AppContext';
import { useAllReviews } from '../data/useReviewData';
import { useAllServices } from '../data/useServiceData';
import { useCompletedUnreviewed } from '../data/useTodoData';
import type { Review } from '../types';

export default function LeaveReviewPage() {
  const { userKey, otherKey, partnerName } = useAppContext();
  const queryClient = useQueryClient();

  const { data: reviews = {}, isLoading: reviewsLoading } = useAllReviews();
  const { data: services = [], isLoading: servicesLoading } = useAllServices();
  const { data: toDos = [] } = useCompletedUnreviewed(otherKey);

  const loading = reviewsLoading || servicesLoading;

  // Split reviews into yours/theirs; recomputed only when reviews/user change.
  const { yourReviews, theirReviews } = useMemo(() => {
    const yours: Review[] = [];
    const theirs: Review[] = [];
    Object.values(reviews).forEach((item) => {
      if (userKey && item.uid === userKey) {
        yours.push(item);
      } else {
        theirs.push(item);
      }
    });
    return { yourReviews: yours, theirReviews: theirs };
  }, [reviews, userKey]);

  const redrawDom = () => {
    queryClient.invalidateQueries(['reviews']);
    queryClient.invalidateQueries(['completedUnreviewed']);
  };

  const yourPreviousReviews = () =>
    yourReviews
      .slice(Math.max(yourReviews.length - 5, 1))
      .reverse()
      .map((review) => (
        <YourPreviousReviews
          key={review.reviewsKey}
          previousReview={review}
          service={review.serviceid}
          otherName={partnerName}
        />
      ));

  const theirPreviousReviews = () =>
    theirReviews
      .slice(Math.max(theirReviews.length - 5, 1))
      .reverse()
      .map((review) => (
        <TheirPreviousReviews
          key={review.reviewsKey}
          previousReview={review}
          service={review.serviceid}
          otherName={partnerName}
        />
      ));

  const showUnreviewed = () =>
    Object.values(toDos)
      // FIXME: ToDo has no `reviewed` field (it uses `reviewId`); this filter is
      // always true. Preserved from the original JS.
      .filter((x) => (x as any).reviewed !== true)
      .map((toDo) => (
        <ReviewTaskCard key={toDo.todosKey} services={services} toDo={toDo} onUpdate={redrawDom} />
      ));

  return (
    <div>
      <SectionHeading icon="fa-solid fa-list-check">Completed Tasks To Review</SectionHeading>
      {loading ? (
        <Loader />
      ) : toDos.length ? (
        showUnreviewed()
      ) : (
        <p className="text-sm text-muted">Nothing to review right now.</p>
      )}

      <SectionHeading icon="fa-solid fa-pen">Previous Reviews Given</SectionHeading>
      {yourReviews.length ? (
        yourPreviousReviews()
      ) : (
        <p className="text-sm text-muted">None yet.</p>
      )}

      <SectionHeading icon="fa-solid fa-heart">Reviews Given To You</SectionHeading>
      {theirReviews.length ? (
        theirPreviousReviews()
      ) : (
        <p className="text-sm text-muted">None yet.</p>
      )}
    </div>
  );
}
