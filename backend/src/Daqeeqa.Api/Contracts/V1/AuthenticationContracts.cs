using System.Text.Json.Serialization;
namespace Daqeeqa.Api.Contracts.V1;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CustomerOtpRequest(string Phone);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record StaffLoginRequest(string Identifier,string Password,string Audience);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CustomerOtpVerifyRequest(Guid ChallengeId,string Code);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record StaffMfaVerifyRequest(Guid ChallengeId,string Code,string Audience);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CustomerRegistrationRequest(string RegistrationToken,string Phone,string Name,string? Email);
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RefreshRequest(string RefreshToken,string Audience);
public sealed record LogoutResponse(bool Revoked);
