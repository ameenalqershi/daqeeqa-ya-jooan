using Daqeeqa.Domain.Identity;
namespace Daqeeqa.Application.Identity;

public interface IOtpCodeProtector
{
    string GenerateCode();
    string Digest(Guid challengeId, string phone, AuthAudience audience, string code);
    bool Matches(OtpChallenge challenge, string code);
}
