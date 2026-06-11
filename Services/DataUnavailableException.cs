namespace WorldCup26.Services;

public class DataUnavailableException(string reason, Exception? inner = null) : Exception(reason, inner);
