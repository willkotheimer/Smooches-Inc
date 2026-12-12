import { useMemo } from 'react';
import RequestCard from './Cards/RequestCard';
import ToDosCard from './Cards/ToDosCard';
import TheirPreviousReviews from './TheirPreviousReviews';
import OrderHistory from './Cards/OrderHistory';
import Card from '../ui/Card';
import SectionHeading from '../ui/SectionHeading';
import { useAppContext } from '../context/AppContext';
import { useAllServices } from '../data/useServiceData';
import { useCompleteTask, useHideTask, useTodoCounts, useUserTodos } from '../data/useTodoData';
import { useAllReviews } from '../data/useReviewData';
import { useTaskLeaderboard } from '../data/useLeaderboardData';

export default function Dashboard() {
  const { userKey, otherKey, partnerName } = useAppContext();

  const { data: services = [] } = useAllServices();
  const { data: requested = [] } = useUserTodos(userKey);
  const { data: todos = [] } = useUserTodos(otherKey);
  const { data: reviews = {} } = useAllReviews();
  const { data: userToDosCount = [] } = useTodoCounts(userKey);
  const { data: leaderboard } = useTaskLeaderboard(userKey);

  const completeTaskMutation = useCompleteTask();
  const hideTaskMutation = useHideTask();

  // Derived values — recomputed only when their inputs change.
  // Reviews written by your partner (the API only returns yours and theirs).
  const theirReviews = useMemo(
    () => Object.values(reviews).filter((item) => Boolean(userKey) && item.uid !== userKey),
    [reviews, userKey],
  );

  const doneTodos = leaderboard?.numberToDos ?? null;
  const avgDoneToDos = leaderboard?.avgToDos ?? null;

  const completeTask = (todosKey: string, time: string | Date) =>
    completeTaskMutation.mutate({ todosKey, time });

  const hideTask = (todosKey: string) => hideTaskMutation.mutate(todosKey);

  const getTask = (servicesKey: string) => services.filter((x) => x.servicesKey === servicesKey);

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

  const showUserRequests = () =>
    userToDosCount.map((toDo, index) => (
      <OrderHistory key={index} toDo={toDo} services={services} />
    ));

  const showRequests = () =>
    todos
      .filter((service) => service.hidden !== true)
      .map((service) => (
        <RequestCard
          key={service.todosKey + Date.now()}
          service={service}
          hideRequest={hideTask}
          task={getTask(service.taskId)}
        />
      ));

  const showToDos = () =>
    requested
      .filter((service) => service.hidden !== true)
      .map((service) => (
        <ToDosCard
          key={service.todosKey + Date.now()}
          todosKey={service.todosKey}
          service={service}
          completeTask={completeTask}
          hideTask={hideTask}
          otherName={partnerName}
          task={getTask(service.taskId)}
        />
      ));

  return (
    <div>
      <SectionHeading icon="fa-solid fa-bell">Services Needing Your Attention</SectionHeading>
      {todos.length ? showToDos() : <p className="text-sm text-muted">Nothing right now.</p>}

      <SectionHeading icon="fa-solid fa-list-check">Services Requested By You</SectionHeading>
      {requested.length ? showRequests() : <p className="text-sm text-muted">No requests yet.</p>}

      <SectionHeading icon="fa-solid fa-heart">Reviews Given To You</SectionHeading>
      {theirReviews && theirReviews.length ? (
        theirPreviousReviews()
      ) : (
        <p className="text-sm text-muted">No reviews yet.</p>
      )}

      <SectionHeading icon="fa-solid fa-chart-simple">Your Stats</SectionHeading>
      <Card>
        <p className="text-sm">
          Finished tasks: <span className="font-bold">{doneTodos}</span>
        </p>
        <p className="text-sm text-muted">
          Completion rate: {((avgDoneToDos as number) * 100).toFixed(2)}%
        </p>
        {userToDosCount && userToDosCount.length > 0 && (
          <div className="mt-2">
            <p className="mb-1 text-xs font-semibold uppercase tracking-wide text-muted">
              Order history
            </p>
            {showUserRequests()}
          </div>
        )}
      </Card>
    </div>
  );
}
