using SQLite;

namespace StokedUp.Tests;

public static class AppConstants
{
    public const string DatabaseFilename = "stokedup.db3";

    public const SQLiteOpenFlags Flags =
        SQLiteOpenFlags.ReadWrite |
        SQLiteOpenFlags.Create |
        SQLiteOpenFlags.FullMutex;
}