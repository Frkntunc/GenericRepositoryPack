using ApplicationService.Features.Common;
using ApplicationService.Services;
using ApplicationService.Services.Common;
using Domain.Events;
using FluentAssertions;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace UnitTest.Application.Events
{
    public sealed record SampleDomainEvent(long UserId) : IDomainEvent;
    public sealed record FailingDomainEvent : IDomainEvent;

    public sealed class EventRecorder
    {
        public List<IDomainEvent> Received { get; } = new();
    }

    public sealed class SampleDomainEventHandler : INotificationHandler<DomainEventNotification<SampleDomainEvent>>
    {
        private readonly EventRecorder _recorder;
        public SampleDomainEventHandler(EventRecorder recorder) => _recorder = recorder;

        public Task Handle(DomainEventNotification<SampleDomainEvent> notification, CancellationToken cancellationToken)
        {
            _recorder.Received.Add(notification.DomainEvent);
            return Task.CompletedTask;
        }
    }

    public sealed class FailingDomainEventHandler : INotificationHandler<DomainEventNotification<FailingDomainEvent>>
    {
        public Task Handle(DomainEventNotification<FailingDomainEvent> notification, CancellationToken cancellationToken)
            => throw new InvalidOperationException("handler failed");
    }

    public class DomainEventPublishingTests
    {
        private readonly Mock<IDeadLetterService> _deadLetter = new();
        private readonly EventRecorder _recorder = new();

        private ResilientDomainEventPublisher CreatePublisher()
        {
            var services = new ServiceCollection();
            services.AddSingleton(_recorder);
            services.AddMediatR(typeof(DomainEventPublishingTests));
            var provider = services.BuildServiceProvider();

            return new ResilientDomainEventPublisher(
                provider.GetRequiredService<IMediator>(), _deadLetter.Object, NullLogger<ResilientDomainEventPublisher>.Instance);
        }

        [Fact]
        public void Wrapper_UsesRuntimeEventType()
        {
            IDomainEvent domainEvent = new SampleDomainEvent(7);

            var notification = DomainEventNotification.Create(domainEvent);

            notification.Should().BeOfType<DomainEventNotification<SampleDomainEvent>>()
                .Which.DomainEvent.Should().Be(domainEvent);
        }

        [Fact]
        public async Task DomainEvents_ReachTheirHandlers()
        {
            await CreatePublisher().PublishAllAsync(new IDomainEvent[] { new SampleDomainEvent(1), new SampleDomainEvent(2) });

            _recorder.Received.Should().Equal(new SampleDomainEvent(1), new SampleDomainEvent(2));
            _deadLetter.Verify(d => d.SendAsync(It.IsAny<IDomainEvent>(), It.IsAny<Exception>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task FailingHandler_IsRetried_ThenSentToDeadLetter_WithoutBlockingOtherEvents()
        {
            await CreatePublisher().PublishAllAsync(new IDomainEvent[] { new FailingDomainEvent(), new SampleDomainEvent(3) });

            _deadLetter.Verify(d => d.SendAsync(It.IsAny<IDomainEvent>(), It.IsAny<InvalidOperationException>(), It.IsAny<CancellationToken>()), Times.Once);
            _recorder.Received.Should().Equal(new SampleDomainEvent(3));
        }
    }
}
