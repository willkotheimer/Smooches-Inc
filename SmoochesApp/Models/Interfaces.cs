namespace SmoochesApp.Models;

/// <summary>Entities that carry Mongoose-style created/updated timestamps.</summary>
public interface ITimestamped
{
    DateTime CreatedAt { get; set; }
    DateTime UpdatedAt { get; set; }
}

/// <summary>Entities keyed to a user uid (the cross-entity join key): the Entra oid, or a
/// legacy Firebase uid for an account that has not signed in through Entra yet.</summary>
public interface IHasUid
{
    string Uid { get; set; }
}
