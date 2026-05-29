@echo off
cd /d "%~dp0"
(
    echo === %DATE% %TIME% ===
    git push origin HEAD 2^>^&1
    echo --- exitcode: %ERRORLEVEL% ---
) > push_result.txt
type push_result.txt
pause
