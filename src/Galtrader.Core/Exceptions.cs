namespace Galtrader.Core;

/// <summary>GOTO 8000 in the original: the game is over (death, retirement...).</summary>
public sealed class GameOverException : Exception { }

/// <summary>GOTO 10000 in the original: leave the program.</summary>
public sealed class ProgramExitException : Exception { }

/// <summary>CONTINUE 5100: enter suspended animation and leave.</summary>
public sealed class SuspendException : Exception { }

/// <summary>Raised by the terminal layer when the player presses CTRL-C.</summary>
public sealed class CtrlCException : Exception { }

/// <summary>Raised by the terminal layer when the client goes away.</summary>
public sealed class DisconnectedException : Exception
{
    public DisconnectedException() : base("Client disconnected") { }
    public DisconnectedException(string m) : base(m) { }
}

/// <summary>RMS error 15: a record lock could not be obtained within the wait period.</summary>
public sealed class LockTimeoutException : Exception
{
    public LockTimeoutException() : base("Record lock timeout") { }
}

/// <summary>RMS error 155: record not found.</summary>
public sealed class RecordNotFoundException : Exception
{
    public RecordNotFoundException(string key) : base("Record not found: " + key) { }
}
