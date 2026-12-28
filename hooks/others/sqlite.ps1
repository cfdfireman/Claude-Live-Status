# Puts one question to a SQLite database and writes the answer, a line for each row, its values set apart by tabs.
# With the library that comes with Windows, opened read-only. The database (as a file: URI) and the question come in
# LIVE_STATUS_DB and LIVE_STATUS_SQL, so that nothing in them is taken for a part of a command line.
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object Text.UTF8Encoding $false
(Get-Process -Id $PID).PriorityClass = 'BelowNormal'

Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class LiveStatusSqlite {
    const string Dll = "winsqlite3.dll";
    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] static extern int sqlite3_open_v2(byte[] name, out IntPtr db, int flags, IntPtr vfs);
    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] static extern int sqlite3_busy_timeout(IntPtr db, int ms);
    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int bytes, out IntPtr query, IntPtr tail);
    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] static extern int sqlite3_step(IntPtr query);
    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] static extern int sqlite3_column_count(IntPtr query);
    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] static extern IntPtr sqlite3_column_text16(IntPtr query, int i);
    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] static extern int sqlite3_finalize(IntPtr query);
    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] static extern int sqlite3_close_v2(IntPtr db);
    [DllImport(Dll, CallingConvention = CallingConvention.StdCall)] static extern IntPtr sqlite3_errmsg16(IntPtr db);
    static byte[] Utf8(string s) { return Encoding.UTF8.GetBytes(s + "\0"); }
    static void Check(IntPtr db, int code) { if (code != 0) throw new Exception(code + " " + Marshal.PtrToStringUni(sqlite3_errmsg16(db))); }
    public static List<string> Ask(string uri, string sql) {
        var rows = new List<string>();
        IntPtr db, query = IntPtr.Zero;
        // 1: read-only. 64: the name is a URI.
        int opened = sqlite3_open_v2(Utf8(uri), out db, 1 | 64, IntPtr.Zero);
        try {
            Check(db, opened);
            sqlite3_busy_timeout(db, 2000);
            Check(db, sqlite3_prepare_v2(db, Utf8(sql), -1, out query, IntPtr.Zero));
            int code;
            while ((code = sqlite3_step(query)) == 100) {
                var row = new string[sqlite3_column_count(query)];
                for (int i = 0; i < row.Length; i++) row[i] = Marshal.PtrToStringUni(sqlite3_column_text16(query, i)) ?? "";
                rows.Add(string.Join("\t", row));
            }
            if (code != 101) Check(db, code);
        } finally { sqlite3_finalize(query); sqlite3_close_v2(db); }
        return rows;
    }
}
'@

try {
    foreach ($row in [LiveStatusSqlite]::Ask($env:LIVE_STATUS_DB, $env:LIVE_STATUS_SQL)) { [Console]::Out.WriteLine($row) }
} catch {
    [Console]::Error.WriteLine($_.Exception.GetBaseException().Message)
    exit 1
}
