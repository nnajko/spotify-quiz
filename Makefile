IMAGE_NAME ?= quiz.api
REGISTRY   ?= ghcr.io/nnajko/quiz.api
TAG        ?= latest

.PHONY: build tag push all

build:
	docker build -t $(IMAGE_NAME):$(TAG) .

tag: build
	docker tag $(IMAGE_NAME):$(TAG) $(REGISTRY)/$(IMAGE_NAME):$(TAG)

push: tag
	docker push $(REGISTRY)/$(IMAGE_NAME):$(TAG)

all: push
