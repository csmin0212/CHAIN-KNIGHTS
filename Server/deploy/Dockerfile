# 도커로 올릴 때 (Server/ 폴더에서): docker build -f deploy/Dockerfile -t chainknights-plaza .
#                                   docker run -d --restart=always -p 8080:8080 chainknights-plaza
FROM ubuntu:24.04 AS build
RUN apt-get update && apt-get install -y --no-install-recommends build-essential python3 && rm -rf /var/lib/apt/lists/*
WORKDIR /src
COPY . .
RUN make clean && make -j"$(nproc)"

FROM ubuntu:24.04
RUN useradd --system --no-create-home chainknights
COPY --from=build /src/bin/gameserver /usr/local/bin/gameserver
USER chainknights
ENV PLAZA_MAX_PER_IP=8 PLAZA_IDLE_SECONDS=45
EXPOSE 8080
CMD ["gameserver", "8080"]
