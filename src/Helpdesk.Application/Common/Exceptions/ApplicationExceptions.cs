namespace Helpdesk.Application.Common.Exceptions;

public class NotFoundException(string message) : Exception(message);

public class ForbiddenAccessException(string message = "Non hai i permessi per eseguire questa operazione.")
    : Exception(message);
