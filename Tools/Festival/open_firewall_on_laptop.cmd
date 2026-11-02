@echo off
rem CHAIN KNIGHTS - run once on each laptop (right-click > Run as administrator).
rem Lets the co-op host (TCP 27888) accept the other laptop, and the plaza client is outbound only.
netsh advfirewall firewall delete rule name="CHAIN KNIGHTS co-op TCP 27888" >nul 2>&1
netsh advfirewall firewall add rule name="CHAIN KNIGHTS co-op TCP 27888" dir=in action=allow protocol=TCP localport=27888 profile=any
if errorlevel 1 (
  echo.
  echo FAILED - right-click this file and choose "Run as administrator".
) else (
  echo.
  echo OK - co-op port 27888 is open on this laptop.
)
pause
