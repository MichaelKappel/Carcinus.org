namespace Carcinus.Domain;

/// <summary>
/// An answer rather than a fault: what the caller wants is missing, not theirs, malformed, or not possible as things stand. Throw one of the
/// four kinds. The website turns each into its HTTP status, and the code may be shown to the caller.
/// Whatever else is thrown is a mistake of this program: it is written down and reported, and its text stays inside.
/// </summary>
public abstract class RefusedException(string code) : Exception(code);

/// <summary>There is nothing like it, or it is not for this caller to know that there is. HTTP 404.</summary>
public sealed class NotFoundException(string code = "not_found") : RefusedException(code);

/// <summary>The key, pass or session is wrong or has ended. HTTP 401.</summary>
public sealed class UnauthorizedException(string code = "unauthorized") : RefusedException(code);

/// <summary>The request itself has to change before it can work. HTTP 400.</summary>
public sealed class InvalidInputException(string code = "invalid_input") : RefusedException(code);

/// <summary>Not possible right now. Reading the current state again shows why. HTTP 409.</summary>
public sealed class ConflictException(string code = "conflict") : RefusedException(code);
