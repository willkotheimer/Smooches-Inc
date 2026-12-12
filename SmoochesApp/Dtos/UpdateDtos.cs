using System.Text.Json.Serialization;
using SmoochesApp.Json;
using SmoochesApp.Models;

namespace SmoochesApp.Dtos;

// Partial-update payloads: only non-null fields are applied to the entity, so a
// PATCH like { "completedTime": "..." } touches nothing else — same as the Node
// (Mongoose findByIdAndUpdate) behavior the React client relies on.
//
// Identity/ownership fields (uid, requesterId, taskId, user1/2 keys) are deliberately
// absent: the server sets them from the caller's token and they can't be PATCHed.

public class ServiceUpdateDto
{
    public string? Name { get; set; }
    public string? Description { get; set; }
    public string? OfferDescription { get; set; }
    public bool? Active { get; set; }
    public string? Source { get; set; }

    public void ApplyTo(Service e)
    {
        if (Name is not null) e.Name = Name;
        if (Description is not null) e.Description = Description;
        if (OfferDescription is not null) e.OfferDescription = OfferDescription;
        if (Active is not null) e.Active = Active.Value;
        if (Source is not null) e.Source = Source;
    }
}

public class ToDoUpdateDto
{
    public string? RequestedTime { get; set; }
    public string? CompletedTime { get; set; }
    public string? ReviewId { get; set; }
    public string? Status { get; set; }
    public bool? Hidden { get; set; }

    public void ApplyTo(ToDo e)
    {
        if (RequestedTime is not null) e.RequestedTime = RequestedTime;
        if (CompletedTime is not null) e.CompletedTime = CompletedTime;
        if (ReviewId is not null) e.ReviewId = ReviewId;
        if (Status is not null) e.Status = Status;
        if (Hidden is not null) e.Hidden = Hidden.Value;
    }
}

public class ReviewUpdateDto
{
    [JsonPropertyName("serviceid")]
    public string? ServiceId { get; set; }

    [JsonPropertyName("toDoid")]
    public string? ToDoId { get; set; }

    public string? ReviewStars { get; set; }
    public string? ReviewText { get; set; }

    [JsonPropertyName("dateTime")]
    [JsonConverter(typeof(FlexibleStringConverter))]
    public string? DateTimeText { get; set; }

    public void ApplyTo(Review e)
    {
        if (ServiceId is not null) e.ServiceId = ServiceId;
        if (ToDoId is not null) e.ToDoId = ToDoId;
        if (ReviewStars is not null) e.ReviewStars = ReviewStars;
        if (ReviewText is not null) e.ReviewText = ReviewText;
        if (DateTimeText is not null) e.DateTimeText = DateTimeText;
    }
}

public class UserJoinUpdateDto
{
    public bool? Confirm { get; set; }

    public void ApplyTo(UserJoin e)
    {
        if (Confirm is not null) e.Confirm = Confirm.Value;
    }
}
