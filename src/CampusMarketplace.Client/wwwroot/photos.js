// Photo manager for the Edit listing page: checks files before uploading, shows upload progress, and lets the
// seller reorder (drag or arrow buttons) and delete. It talks to this site's own handlers; the API token stays on the server.
(function () {
    var root = document.getElementById("photo-manager");
    if (!root) {
        return;
    }

    var list = root.querySelector("[data-photo-list]");
    var errorBox = root.querySelector("[data-photo-error]");
    var addLabel = root.querySelector("[data-photo-add]");
    var input = addLabel.querySelector("input[type=file]");
    var token = root.querySelector("input[name=__RequestVerificationToken]").value;
    var config = {
        uploadUrl: root.dataset.uploadUrl,
        reorderUrl: root.dataset.reorderUrl,
        deleteUrl: root.dataset.deleteUrl,
        maxPhotos: parseInt(root.dataset.maxPhotos, 10),
        maxBytes: parseInt(root.dataset.maxBytes, 10),
        allowedTypes: root.dataset.allowedTypes.split(",")
    };

    // Returns a message when the file must not be uploaded, otherwise null. "count" is the photos already on the page.
    function checkFile(file, count) {
        if (config.allowedTypes.indexOf(file.type) < 0) {
            return "is not a JPEG, PNG or WebP image.";
        }
        if (file.size === 0) {
            return "is empty.";
        }
        if (file.size > config.maxBytes) {
            return "is larger than " + Math.floor(config.maxBytes / (1024 * 1024)) + " MB.";
        }
        if (count >= config.maxPhotos) {
            return "cannot be added: a listing can have at most " + config.maxPhotos + " photos.";
        }
        return null;
    }

    function showError(message) {
        errorBox.textContent = message || "";
        errorBox.hidden = !message;
    }

    function signIn(body) {
        window.location.href = body && body.signInUrl ? body.signInUrl : "/signin";
    }

    function parse(text) {
        try { return JSON.parse(text); } catch (e) { return {}; }
    }

    function photoIds() {
        return Array.prototype.map.call(list.children, function (li) { return li.dataset.photoId; })
            .filter(function (id) { return !!id; });
    }

    function renderControls(li) {
        var controls = li.querySelector("[data-photo-controls]");
        controls.hidden = false;
        controls.textContent = "";
        [["←", "Move left", -1], ["→", "Move right", 1]].forEach(function (b) {
            var button = document.createElement("button");
            button.type = "button";
            button.textContent = b[0];
            button.setAttribute("aria-label", b[1] + ": " + li.querySelector(".photo-name").textContent);
            button.addEventListener("click", function () { move(li, b[2]); });
            controls.appendChild(button);
        });
        var del = document.createElement("button");
        del.type = "button";
        del.textContent = "Delete";
        del.addEventListener("click", function () { remove(li); });
        controls.appendChild(del);
        li.draggable = true;
    }

    function addPhoto(photo) {
        var li = document.createElement("li");
        li.className = "photo";
        li.dataset.photoId = photo.id;
        var img = document.createElement("img");
        img.src = photo.url;
        img.alt = photo.name;
        var name = document.createElement("span");
        name.className = "photo-name";
        name.textContent = photo.name;
        var controls = document.createElement("span");
        controls.setAttribute("data-photo-controls", "");
        li.appendChild(img);
        li.appendChild(name);
        li.appendChild(controls);
        list.appendChild(li);
        renderControls(li);
        return li;
    }

    function post(url, options) {
        options.method = "POST";
        options.headers = Object.assign({ "RequestVerificationToken": token }, options.headers || {});
        return fetch(url, options).then(function (response) {
            return response.text().then(function (text) { return { status: response.status, body: parse(text) }; });
        });
    }

    function failure(result, fallback) {
        if (result.status === 401) {
            signIn(result.body);
            return;
        }
        showError(result.body && result.body.error ? result.body.error : fallback);
    }

    function saveOrder(snapshot) {
        return post(config.reorderUrl, { headers: { "Content-Type": "application/json" }, body: JSON.stringify({ orderedIds: photoIds() }) })
            .then(function (result) {
                if (result.status === 200) {
                    showError("");
                    return;
                }
                // Put the photos back the way the server still has them.
                snapshot.forEach(function (li) { list.appendChild(li); });
                failure(result, "The order could not be saved.");
            })
            .catch(function () {
                snapshot.forEach(function (li) { list.appendChild(li); });
                showError("The order could not be saved. Check your connection and try again.");
            });
    }

    function move(li, direction) {
        var snapshot = Array.prototype.slice.call(list.children);
        var sibling = direction < 0 ? li.previousElementSibling : li.nextElementSibling;
        if (!sibling) {
            return;
        }
        if (direction < 0) { list.insertBefore(li, sibling); } else { list.insertBefore(sibling, li); }
        saveOrder(snapshot);
    }

    function remove(li) {
        if (!window.confirm("Delete this photo?")) {
            return;
        }
        post(config.deleteUrl + "&photoId=" + encodeURIComponent(li.dataset.photoId), {}).then(function (result) {
            if (result.status === 200) {
                li.remove();
                showError("");
            } else {
                failure(result, "The photo could not be deleted.");
            }
        }).catch(function () { showError("The photo could not be deleted. Check your connection and try again."); });
    }

    // Drag and drop: the dragged photo moves as the pointer passes over the others; the order is saved once on drop.
    var dragging = null;
    var snapshotAtStart = null;
    list.addEventListener("dragstart", function (e) {
        dragging = e.target.closest("li");
        snapshotAtStart = Array.prototype.slice.call(list.children);
        if (e.dataTransfer) { e.dataTransfer.effectAllowed = "move"; e.dataTransfer.setData("text/plain", dragging.dataset.photoId); }
    });
    list.addEventListener("dragover", function (e) {
        var over = e.target.closest("li");
        if (!dragging || !over || over === dragging) {
            return;
        }
        e.preventDefault();
        var box = over.getBoundingClientRect();
        var after = e.clientX > box.left + box.width / 2;
        list.insertBefore(dragging, after ? over.nextElementSibling : over);
    });
    list.addEventListener("drop", function (e) { e.preventDefault(); });
    list.addEventListener("dragend", function () {
        if (!dragging) {
            return;
        }
        var snapshot = snapshotAtStart;
        dragging = null;
        var changed = photoIds().join() !== snapshot.map(function (li) { return li.dataset.photoId; }).join();
        if (changed) {
            saveOrder(snapshot);
        }
    });

    // Uploads go one at a time so the photo cap and the display order are decided in the order the files were picked.
    function upload(file) {
        return new Promise(function (resolve) {
            var item = document.createElement("li");
            item.className = "photo uploading";
            var label = document.createElement("span");
            label.className = "photo-name";
            label.textContent = file.name;
            var bar = document.createElement("progress");
            bar.max = 100;
            bar.value = 0;
            item.appendChild(label);
            item.appendChild(bar);
            list.appendChild(item);

            var xhr = new XMLHttpRequest();
            xhr.open("POST", config.uploadUrl);
            xhr.setRequestHeader("RequestVerificationToken", token);
            xhr.upload.onprogress = function (e) {
                if (e.lengthComputable) { bar.value = Math.round((e.loaded / e.total) * 100); }
            };
            xhr.onload = function () {
                item.remove();
                var body = parse(xhr.responseText);
                if (xhr.status === 200 && body.item) {
                    addPhoto(body.item);
                } else if (xhr.status === 413) {
                    showError(file.name + " is too large to upload.");
                } else {
                    failure({ status: xhr.status, body: body }, file.name + " could not be uploaded.");
                    if (xhr.status !== 401 && body.error) { showError(file.name + ": " + body.error); }
                }
                resolve();
            };
            xhr.onerror = function () {
                item.remove();
                showError(file.name + " could not be uploaded. Check your connection and try again.");
                resolve();
            };
            var form = new FormData();
            form.append("file", file, file.name);
            xhr.send(form);
        });
    }

    input.addEventListener("change", function () {
        var files = Array.prototype.slice.call(input.files);
        input.value = "";
        showError("");
        var problems = [];
        var accepted = [];
        var count = list.querySelectorAll("li[data-photo-id]").length;
        files.forEach(function (file) {
            var problem = checkFile(file, count);
            if (problem) {
                problems.push(file.name + " " + problem);
            } else {
                accepted.push(file);
                count += 1;
            }
        });
        if (problems.length) {
            showError(problems.join(" "));
        }
        accepted.reduce(function (chain, file) {
            return chain.then(function () { return upload(file); });
        }, Promise.resolve());
    });

    // Everything that needs a script appears only once the script is running.
    Array.prototype.forEach.call(list.children, renderControls);
    addLabel.hidden = false;
})();
