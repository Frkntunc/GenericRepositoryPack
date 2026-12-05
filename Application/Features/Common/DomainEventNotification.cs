using Domain.Events;
using MediatR;
using System.Collections.Concurrent;
using System.Linq.Expressions;

namespace ApplicationService.Features.Common
{
    /// <summary>
    /// Domain katmanı MediatR'a bağımlı olmadığından <see cref="IDomainEvent"/> bir <see cref="INotification"/> değildir.
    /// Olaylar MediatR üzerinden bu sarmalayıcı ile yayınlanır. Handler örneği:
    /// <code>
    /// public class UserCreatedHandler : INotificationHandler&lt;DomainEventNotification&lt;UserCreatedEvent&gt;&gt; { ... }
    /// </code>
    /// Yayınlama hata verirse tüm handler'lar yeniden çalıştırılabilir; handler'lar idempotent yazılmalıdır.
    /// </summary>
    public sealed class DomainEventNotification<TDomainEvent> : INotification
        where TDomainEvent : IDomainEvent
    {
        public DomainEventNotification(TDomainEvent domainEvent)
        {
            DomainEvent = domainEvent;
        }

        public TDomainEvent DomainEvent { get; }
    }

    public static class DomainEventNotification
    {
        private static readonly ConcurrentDictionary<Type, Func<IDomainEvent, INotification>> Factories = new();

        /// <summary>Olayın çalışma zamanı tipine göre <see cref="DomainEventNotification{TDomainEvent}"/> üretir.</summary>
        public static INotification Create(IDomainEvent domainEvent)
        {
            ArgumentNullException.ThrowIfNull(domainEvent);
            return Factories.GetOrAdd(domainEvent.GetType(), BuildFactory)(domainEvent);
        }

        private static Func<IDomainEvent, INotification> BuildFactory(Type eventType)
        {
            var notificationType = typeof(DomainEventNotification<>).MakeGenericType(eventType);
            var ctor = notificationType.GetConstructor(new[] { eventType })!;

            var parameter = Expression.Parameter(typeof(IDomainEvent), "e");
            var body = Expression.Convert(Expression.New(ctor, Expression.Convert(parameter, eventType)), typeof(INotification));
            return Expression.Lambda<Func<IDomainEvent, INotification>>(body, parameter).Compile();
        }
    }
}
