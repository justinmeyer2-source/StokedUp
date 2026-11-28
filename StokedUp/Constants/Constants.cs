using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.Maui.Storage;
using SQLite;

namespace StokedUp.Constants
{
    public static class Constants
    {
        public const string DatabaseFilename = "stokedup.db3";

        public const SQLite.SQLiteOpenFlags Flags =
            SQLite.SQLiteOpenFlags.ReadWrite |
            SQLite.SQLiteOpenFlags.Create |
            SQLite.SQLiteOpenFlags.SharedCache |
            SQLite.SQLiteOpenFlags.FullMutex;

        public static string DatabasePath =>
            Path.Combine(FileSystem.AppDataDirectory, DatabaseFilename);
    }
}
