namespace Kronyx.Application.Common;

/// <summary>Usuário autenticado da requisição (usado para registrar a autoria das mudanças).</summary>
public interface ICurrentUser
{
    string Login { get; }
}
